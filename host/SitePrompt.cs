using System;
using System.Drawing;
using System.Windows.Forms;

namespace CompatTab
{
    // Asks before the viewer opens another site. The page cannot change this Windows dialog or
    // answer it. Every way out except the Allow button means no.
    internal sealed class SitePrompt : Form
    {
        // A click or key press meant for the page must not land on Allow as the prompt appears.
        const int AllowDelay=1000;
        static bool pending;

        readonly Label title, firstLabel, firstSite, fromLabel, fromSite, toLabel, toSite, longSite, scope, warning;
        readonly bool moved;
        readonly Panel bar;
        readonly Button allow, cancel;
        readonly Timer delay=new Timer { Interval=AllowDelay };
        Font body, bold, heading, address, addressBold;
        Form host;
        float scale=1f;

        // All sites are validated ASCII origins. Call this on the UI thread of the viewer.
        // The site opened first is shown only if the viewer has moved on from it.
        internal static bool Confirm(Form owner,string from,string destination,bool popup,string initial=null)
        {
            // The page keeps running behind the prompt and can ask again. Refuse a second question.
            if (pending || !Usable(owner)) return false;
            pending=true;
            try
            {
                using (var prompt=new SitePrompt(from,destination,popup,initial)) return prompt.Ask(owner);
            }
            finally { pending=false; }
        }

        static bool Usable(Form owner)
        {
            return owner!=null && !owner.IsDisposed && !owner.Disposing && owner.IsHandleCreated &&
                owner.Visible && Native.IsWindowVisible(owner.Handle);
        }

        // Only one question can be pending in this viewer process. Show window
        // should reveal that question, leaving the decision to the user.
        internal static void RevealPending()
        {
            if (!pending) return;
            foreach (Form form in Application.OpenForms) {
                var prompt=form as SitePrompt;
                if (prompt==null || prompt.DialogResult!=DialogResult.None ||
                    !Usable(prompt) || !Usable(prompt.host)) continue;
                prompt.HoldAllow();
                prompt.Activate();
                return;
            }
        }

        // Creates no window, so tests can check the content and layout without showing anything.
        internal SitePrompt(string from,string destination,bool popup,string initial=null)
        {
            moved=!String.IsNullOrEmpty(initial) && initial!=from;
            bool contrast=SystemInformation.HighContrast;
            Color page=contrast ? SystemColors.Window : Color.White;
            Color ink=contrast ? SystemColors.WindowText : Color.FromArgb(22,35,55);
            Color muted=contrast ? ink : Color.FromArgb(83,98,120);

            Text="CompatTab";
            AccessibleRole=AccessibleRole.Dialog;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.Manual;
            MinimizeBox=MaximizeBox=ShowInTaskbar=false;
            BackColor=page;
            ForeColor=ink;

            title=AddLabel(Strings.SiteTitle(popup),ink);
            firstLabel=AddLabel(Strings.SiteFirst,muted);
            firstSite=AddLabel(initial,muted);
            firstLabel.Visible=firstSite.Visible=moved;
            fromLabel=AddLabel(Strings.SiteFrom,muted);
            fromSite=AddLabel(from,ink);
            toLabel=AddLabel(Strings.SiteTo,ink);
            toSite=AddLabel(destination,ink);
            longSite=AddLabel(Strings.SiteLong,ink);
            scope=AddLabel(Strings.SiteScope,ink);
            warning=AddLabel(Strings.SiteWarning,ink);
            AddFrame(fromSite,contrast ? page : Color.FromArgb(247,249,252),contrast ? ink : Color.FromArgb(215,223,234),1);
            AddFrame(toSite,contrast ? page : Color.FromArgb(238,243,255),contrast ? ink : Color.FromArgb(35,85,204),2);
            AddFrame(warning,contrast ? page : Color.FromArgb(255,247,230),contrast ? ink : Color.FromArgb(198,106,0),1);

            // No access keys. Windows Forms would also accept the plain letter, without Alt.
            allow=new Button { Text=Strings.SiteAllow, UseMnemonic=false, Enabled=false, TabIndex=0 };
            cancel=new Button { Text=Strings.Cancel, UseMnemonic=false, TabIndex=1 };
            allow.AccessibleDescription=cancel.AccessibleDescription=Strings.SiteTo+" "+destination;
            allow.Click+=(s,e)=>{ if (allow.Enabled) DialogResult=DialogResult.OK; };
            bar=new Panel { BackColor=contrast ? page : Color.FromArgb(243,245,249) };
            bar.Controls.Add(allow);
            bar.Controls.Add(cancel);
            Controls.Add(bar);
            // There is no AcceptButton. Enter presses the focused button, which is Cancel at first.
            CancelButton=cancel;
            ActiveControl=cancel;
            delay.Tick+=(s,e)=>{ delay.Stop(); allow.Enabled=true; };
        }

        Label AddLabel(string text,Color color)
        {
            var label=new Label { Text=text, ForeColor=color, UseMnemonic=false };
            Controls.Add(label);
            return label;
        }

        void AddFrame(Label label,Color fill,Color edge,int thickness)
        {
            label.BackColor=fill;
            label.Paint+=(s,e)=>{
                // Half of the line falls outside the label.
                using (var pen=new Pen(edge,S(thickness)*2)) e.Graphics.DrawRectangle(pen,label.ClientRectangle);
            };
        }

        bool Ask(Form owner)
        {
            host=owner;
            Icon=host.Icon;
            EventHandler changed=(s,e)=>{ if (!Usable(host)) Dismiss(); };
            EventHandler destroyed=(s,e)=>{ if (!host.RecreatingHandle) Dismiss(); };
            FormClosedEventHandler closed=(s,e)=>Dismiss();
            host.VisibleChanged+=changed;
            host.HandleDestroyed+=destroyed;
            host.FormClosed+=closed;
            try
            {
                // Start on the monitor of the viewer so that Windows applies its scaling.
                Location=new Point(host.Left+host.Width/2,host.Top+host.Height/2);
                // Pass only the handle. The viewer counts, hides and shows its OwnedForms as pop-ups.
                return ShowDialog(new HwndOwner(host.Handle))==DialogResult.OK && Usable(host);
            }
            finally
            {
                host.VisibleChanged-=changed;
                host.HandleDestroyed-=destroyed;
                host.FormClosed-=closed;
            }
        }

        // The viewer was hidden or closed, for example with its Chrome tab.
        void Dismiss()
        {
            DialogResult=DialogResult.Cancel;
            // The modal loop checks the result only after another message arrives.
            if (IsHandleCreated) BeginInvoke(new Action(()=>{}));
        }

        void HoldAllow()
        {
            ActiveControl=cancel;
            allow.Enabled=false;
            delay.Stop();
            delay.Start();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle desktop=Screen.FromHandle(host.Handle).WorkingArea;
            Arrange(Native.Scale(Handle),desktop);
            Location=new Point(
                Math.Max(desktop.Left,Math.Min(host.Left+(host.Width-Width)/2,desktop.Right-Width)),
                Math.Max(desktop.Top,Math.Min(host.Top+(host.Height-Height)/2,desktop.Bottom-Height)));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            HoldAllow();
        }

        // The click that brings the prompt back to the front must not press Allow either.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            HoldAllow();
        }

        // Windows destroys the prompt together with the window that owns it.
        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (!RecreatingHandle && DialogResult==DialogResult.None) DialogResult=DialogResult.Cancel;
            base.OnHandleDestroyed(e);
        }

        protected override bool ProcessCmdKey(ref Message message,Keys keys)
        {
            // A key still held down from the page repeats into the prompt. Wait for a new key press.
            const long Repeated=0x40000000;
            return (message.LParam.ToInt64() & Repeated)!=0 || base.ProcessCmdKey(ref message,keys);
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            const int WM_DPICHANGED=0x02E0;
            if (message.Msg!=WM_DPICHANGED) return;
            // Dragged to a monitor with another scale. Use the position that Windows suggests.
            var area=(Native.RECT)message.GetLParam(typeof(Native.RECT));
            var place=new Point(area.Left,area.Top);
            Arrange((message.WParam.ToInt64() & 0xffff)/96f,Screen.FromPoint(place).WorkingArea);
            Location=place;
        }

        int S(int value) { return (int)Math.Round(value*scale); }

        // Shows both addresses in full, without scrolling. If the prompt is too tall, it becomes
        // wider. Only then does an enlarged Windows text size shrink toward the standard one.
        internal void Arrange(float dpiScale,Rectangle desktop)
        {
            const float Smallest=9f;
            scale=dpiScale;
            int widest=desktop.Width-S(80), tallest=desktop.Height-S(48);
            float points=Math.Max(Smallest,SystemFonts.MessageBoxFont.SizeInPoints);
            while (true)
            {
                float size=points*96f/72f*scale;
                SetFonts(size);
                int width=Math.Min(widest,(int)(size*38));
                while (Place(width)>tallest && width<widest) width=Math.Min(widest,width+(int)(size*8));
                if (ClientSize.Height<=tallest || points<=Smallest) break;
                points=Math.Max(Smallest,points-1f);
            }
            // Windows sizes the frame for this monitor, .NET for the primary one.
            Native.RECT actual;
            if (IsHandleCreated && Native.GetClientRect(Handle,out actual))
                Size+=ClientSize-new Size(actual.Right,actual.Bottom);
        }

        void SetFonts(float size)
        {
            Font[] old={body,bold,heading,address,addressBold};
            FontFamily family=SystemFonts.MessageBoxFont.FontFamily;
            body=new Font(family,size,GraphicsUnit.Pixel);
            bold=new Font(family,size,FontStyle.Bold,GraphicsUnit.Pixel);
            heading=new Font(family,size*1.35f,FontStyle.Bold,GraphicsUnit.Pixel);
            // Fixed width keeps look-alike letters such as l and 1 or rn and m apart.
            address=new Font("Consolas",size*1.1f,GraphicsUnit.Pixel);
            addressBold=new Font("Consolas",size*1.1f,FontStyle.Bold,GraphicsUnit.Pixel);
            Font=body;
            title.Font=heading;
            toLabel.Font=longSite.Font=bold;
            firstSite.Font=fromSite.Font=address;
            toSite.Font=addressBold;
            foreach (Font font in old) if (font!=null) font.Dispose();
        }

        // Returns the height of the content at this text width.
        int Place(int width)
        {
            int margin=S(24);
            fromSite.Padding=toSite.Padding=warning.Padding=new Padding(S(10),S(8),S(10),S(8));
            int y=PlaceText(title,S(20),width)+S(14);
            if (moved)
            {
                y=PlaceText(firstLabel,y,width)+S(2);
                y=PlaceText(firstSite,y,width)+S(12);
            }
            y=PlaceText(fromLabel,y,width)+S(4);
            y=PlaceText(fromSite,y,width)+S(12);
            y=PlaceText(toLabel,y,width)+S(4);
            y=PlaceText(toSite,y,width);
            // A familiar name at the start of a long address can hide the real site at its end.
            bool wrapped=toSite.Height>toSite.GetPreferredSize(Size.Empty).Height;
            longSite.Visible=wrapped;
            if (wrapped) y=PlaceText(longSite,y+S(6),width);
            y=PlaceText(scope,y+S(14),width)+S(14);
            y=PlaceText(warning,y,width)+S(20);

            int height=Math.Max(S(32),body.Height+S(12)), right=margin+width;
            int cancelWidth=ButtonWidth(cancel), allowWidth=ButtonWidth(allow);
            bar.SetBounds(0,y,width+margin*2,height+S(28));
            cancel.SetBounds(right-cancelWidth,S(14),cancelWidth,height);
            allow.SetBounds(cancel.Left-S(8)-allowWidth,S(14),allowWidth,height);
            ClientSize=new Size(bar.Width,bar.Bottom);
            return bar.Bottom;
        }

        int PlaceText(Label label,int y,int width)
        {
            // Labels draw plain text a sixth of the font height inside their left edge.
            int inset=label.Padding.Left>0 ? 0 : (int)Math.Ceiling(label.Font.Height/6f);
            int height=label.GetPreferredSize(new Size(width+inset,0)).Height;
            label.SetBounds(S(24)-inset,y,width+inset,height);
            return y+height;
        }

        int ButtonWidth(Button button)
        {
            return Math.Max(S(96),TextRenderer.MeasureText(button.Text,body).Width+S(32));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            delay.Dispose();
            foreach (Font font in new[]{body,bold,heading,address,addressBold}) if (font!=null) font.Dispose();
        }
    }
}
