using System;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace CompatTab
{
    internal sealed class Launcher : Form
    {
        readonly Panel fields=new Panel { AutoScroll=true, TabIndex=0 };
        readonly Label address=new Label { TabIndex=0 };
        // Keep the input bounded but allow the parser to detect a paste longer than a valid URL.
        readonly TextBox url=new TextBox { TabIndex=1, MaxLength=Target.UrlLimit*2 };
        readonly Label trust=new Label { TabIndex=2, UseMnemonic=false };
        readonly Label error=new Label { TabIndex=3, UseMnemonic=false, LiveSetting=AutomationLiveSetting.Assertive };
        readonly Label modeLabel=new Label { TabIndex=4 };
        readonly ComboBox mode=new ComboBox { TabIndex=5, DropDownStyle=ComboBoxStyle.DropDownList };
        readonly Label languageLabel=new Label { TabIndex=6 };
        readonly ComboBox language=new ComboBox { TabIndex=7, DropDownStyle=ComboBoxStyle.DropDownList };
        readonly Button open=new Button { TabIndex=8 };
        readonly Button cancel=new Button { TabIndex=9, DialogResult=DialogResult.Cancel };
        readonly int[] modes;
        Uri target;
        bool tooLong;
        Font body;
        float scale, dpiScale, pixelsAt96;
        Rectangle workArea;
        Size maxClient;

        public static Uri Prompt(int[] modes, ref int selected)
        {
            using (var dialog=new Launcher(modes,selected))
            {
                if (dialog.ShowDialog()!=DialogResult.OK) return null;
                selected=dialog.SelectedMode;
                return dialog.target;
            }
        }

        int SelectedMode { get { return mode.SelectedIndex<=0 ? 0 : modes[modes.Length-mode.SelectedIndex]; } }

        internal Launcher(int[] modes,int selected)
        {
            this.modes=modes;
            Text="CompatTab";
            Icon=AppIcon.Shared;
            AccessibleRole=AccessibleRole.Dialog;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;
            AutoScaleMode=AutoScaleMode.None;
            error.ForeColor=SystemInformation.HighContrast ? SystemColors.ControlText : Color.Firebrick;

            fields.Controls.AddRange(new Control[]{address,url,error,modeLabel,mode,languageLabel,language});
            Controls.AddRange(new Control[]{fields,trust,open,cancel});
            foreach (Control field in new Control[]{url,mode,language})
                field.Enter+=(s,e)=>Reveal(field);
            modeLabel.Visible=mode.Visible=modes.Length>0;
            mode.Items.Add(Strings.DefaultMode);
            for (int i=modes.Length-1;i>=0;i--) mode.Items.Add("IE "+modes[i]);
            mode.SelectedIndex=selected==0 ? 0 : modes.Length-Array.IndexOf(modes,selected);
            language.Items.AddRange(Strings.Names);
            language.SelectedIndex=Strings.Index;
            language.SelectedIndexChanged+=(s,e)=>{
                if (language.SelectedIndex<0) return;
                Strings.SetLanguage(Strings.Codes[language.SelectedIndex]);
                Localize();
            };
            Localize();

            url.TextChanged+=(s,e)=>{ if (error.Text.Length>0) SetError(false); };
            open.Click+=(s,e)=>{
                target=Target.ParseManual(url.Text,out tooLong);
                if (target!=null) DialogResult=DialogResult.OK;
                else {
                    SetError(true);
                    SelectAddress();
                }
            };
            AcceptButton=open;
            CancelButton=cancel;
            ActiveControl=url;
        }

        static string Caption(string text,string mnemonic)
        {
            return text.Replace("(&"+mnemonic+")","").Replace("&","").Replace("  "," ");
        }

        void Localize()
        {
            address.Text=Strings.Address;
            url.AccessibleName=Caption(address.Text,"A");
            modeLabel.Text=Strings.Profile;
            mode.AccessibleName=Caption(modeLabel.Text,"M");
            mode.Items[0]=Strings.DefaultMode;
            languageLabel.Text=Strings.Language;
            language.AccessibleName=Caption(languageLabel.Text,"L");
            open.Text=Strings.Open;
            open.AccessibleName=Caption(open.Text,"O");
            cancel.Text=cancel.AccessibleName=Strings.Cancel;
            trust.Text=open.AccessibleDescription=Strings.Trust;
            // A shorter translation can fit at a larger size. The window may also have
            // moved to a different monitor with the same DPI since the last layout.
            if (body!=null)
            {
                if (IsHandleCreated) workArea=Screen.FromHandle(Handle).WorkingArea;
                ResetSize(body.FontFamily);
            }
            SetError(error.Text.Length>0);
            if (body!=null && !workArea.Contains(Bounds))
                Location=new Point(Math.Max(workArea.Left,Math.Min(Left,workArea.Right-Width)),
                    Math.Max(workArea.Top,Math.Min(Top,workArea.Bottom-Height)));
        }

        static string ErrorText(string message)
        {
            return SystemInformation.HighContrast ? "["+Strings.AddressError+"] "+message : message;
        }

        void SetError(bool invalid)
        {
            error.Text=invalid ? ErrorText(tooLong ? Strings.AddressTooLong :
                String.IsNullOrWhiteSpace(url.Text) ? Strings.EmptyAddress : Strings.BadAddress) : "";
            url.AccessibleDescription=invalid ? error.Text+" "+trust.Text : trust.Text;
            if (body!=null) Fit();
        }

        // Include the label (or error) if it fits, always leaving the focused field visible.
        void Reveal(Control field)
        {
            if (field==null || !fields.IsHandleCreated || !fields.VerticalScroll.Visible || !fields.Contains(field)) return;
            Label context=field==url ? (error.Text.Length==0 ? address : error) :
                field==mode ? modeLabel : languageLabel;
            fields.ScrollControlIntoView(context);
            fields.ScrollControlIntoView(field);
        }

        void SelectAddress()
        {
            ActiveControl=url;
            url.SelectAll();
            Reveal(url);
        }

        protected override bool ProcessCmdKey(ref Message message,Keys keys)
        {
            if (keys==(Keys.Control|Keys.L) || keys==(Keys.Alt|Keys.D))
            {
                SelectAddress();
                return true;
            }
            if (fields.VerticalScroll.Visible && !(ActiveControl is ComboBox) && (keys==Keys.PageUp || keys==Keys.PageDown))
            {
                int step=Math.Max(1,fields.ClientSize.Height-body.Height);
                int y=-fields.AutoScrollPosition.Y+(keys==Keys.PageUp ? -step : step);
                fields.AutoScrollPosition=new Point(0,Math.Max(0,y));
                return true;
            }
            return base.ProcessCmdKey(ref message,keys);
        }

        protected override void OnLoad(EventArgs e)
        {
            using (Graphics g=CreateGraphics())
            using (Font system=SystemFonts.MessageBoxFont)
                Arrange(g.DpiX/96f,Screen.FromHandle(Handle).WorkingArea,system);
            base.OnLoad(e);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            using (Font system=SystemFonts.MessageBoxFont)
                Arrange(e.DeviceDpiNew/96f,Screen.FromRectangle(e.SuggestedRectangle).WorkingArea,system);
        }

        internal void Arrange(float dpiScale,Size area,Font system)
        {
            Arrange(dpiScale,new Rectangle(Point.Empty,area),system);
        }

        internal void Arrange(float dpiScale,Rectangle area,Font system)
        {
            this.dpiScale=dpiScale;
            workArea=area;
            pixelsAt96=Math.Max(10f,system.SizeInPoints)*96f/72f;
            ResetSize(system.FontFamily);
            Fit();
        }

        void ResetSize(FontFamily family)
        {
            scale=dpiScale;
            SetBody(family);
            maxClient=new Size(Math.Min(workArea.Width-S(12),Math.Max(S(550),body.Height*28)),
                workArea.Height-Math.Max(S(36),Height-ClientSize.Height));
        }

        void SetBody(FontFamily family)
        {
            float pixels=pixelsAt96*scale;
            // WinForms can keep the previous Font reference when the two fonts compare equal.
            if (body==null || body.Size!=pixels || body.Name!=family.Name)
            {
                Font old=body;
                Font=body=new Font(family,pixels,GraphicsUnit.Pixel);
                if (old!=null) old.Dispose();
            }
        }

        int S(int value) { return (int)Math.Round(value*scale); }

        void Fit()
        {
            SuspendLayout();
            fields.SuspendLayout();
            fields.AutoScrollPosition=Point.Empty;
            int width=maxClient.Width;
            if (!Place(width,false))
            {
                // Only step down if even one focused row cannot fit above the warning.
                while (!Place(width,true))
                {
                    scale=Math.Max(1f,scale-0.25f);
                    SetBody(body.FontFamily);
                }
            }
            fields.ResumeLayout(true);
            ResumeLayout(true);
            Reveal(ActiveControl);
        }

        // Keep the ActiveX warning and both actions together, even when the fields need to scroll.
        bool Place(int width,bool compact)
        {
            int left=S(compact ? 6 : width<S(420) ? 12 : 24), space=width-2*left;
            int gap=S(compact ? 4 : 8), padding=S(compact ? 4 : 16);
            int inset=Math.Max(0,left-(int)Math.Ceiling(body.Height/6f)), lineWidth=width-2*inset;
            int warning=trust.GetPreferredSize(new Size(lineWidth,0)).Height;
            int buttonHeight=Math.Max(S(35),body.Height+S(compact ? 8 : 12));
            int buttonPadding=S(compact ? 12 : 28);
            int openWidth=Math.Max(S(120),TextRenderer.MeasureText(open.Text,body).Width+buttonPadding);
            int cancelWidth=Math.Max(S(88),TextRenderer.MeasureText(cancel.Text,body).Width+buttonPadding);
            bool stack=openWidth+gap+cancelWidth>space;
            int available=maxClient.Height-warning-gap*2-padding-buttonHeight-(stack ? buttonHeight+gap : 0);
            if (compact && scale>1f && available<Math.Max(url.PreferredHeight,language.PreferredHeight)+gap+body.Height)
                return false;
            int height=PlaceFields(width,left,compact);
            if (height>available)
            {
                if (!compact) return false;
                height=PlaceFields(width-Math.Max(S(17),SystemInformation.VerticalScrollBarWidth),left,true);
            }
            fields.SetBounds(0,0,width,compact ? available : height);
            fields.AutoScrollMinSize=new Size(0,height);
            trust.SetBounds(inset,fields.Bottom+gap,lineWidth,warning);
            int right=width-left, y=trust.Bottom+gap;
            if (stack) {
                open.SetBounds(left,y,space,buttonHeight);
                cancel.SetBounds(left,open.Bottom+gap,space,buttonHeight);
            } else {
                open.SetBounds(right-openWidth-gap-cancelWidth,y,openWidth,buttonHeight);
                cancel.SetBounds(right-cancelWidth,y,cancelWidth,buttonHeight);
            }
            ClientSize=new Size(width,cancel.Bottom+padding);
            return true;
        }

        int PlaceFields(int width,int left,bool compact)
        {
            int space=width-2*left, gap=S(8);
            // Labels already inset their text by about a sixth of the font height.
            int inset=Math.Max(0,left-(int)Math.Ceiling(body.Height/6f)), lineWidth=width-2*inset;
            address.SetBounds(inset,S(compact ? 4 : 16),lineWidth,address.GetPreferredSize(new Size(lineWidth,0)).Height);
            url.SetBounds(left,address.Bottom+S(compact ? 2 : 5),space,url.PreferredHeight);
            // Reserve a line on roomy screens. On short screens let the lists use it until needed.
            int messageHeight=0;
            if (compact)
                messageHeight=error.Text.Length==0 ? 0 : error.GetPreferredSize(new Size(lineWidth,0)).Height;
            else
                foreach (string message in new[]{Strings.EmptyAddress,Strings.BadAddress,Strings.AddressTooLong})
                    messageHeight=Math.Max(messageHeight,TextRenderer.MeasureText(ErrorText(message),body,new Size(lineWidth,0),
                        TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height);
            error.SetBounds(inset,url.Bottom+S(4),lineWidth,messageHeight);

            int labelWidth=languageLabel.PreferredWidth;
            if (modes.Length>0) labelWidth=Math.Max(labelWidth,modeLabel.PreferredWidth);
            int listWidth=Math.Max(S(130),body.Height*7);
            bool stack=labelWidth+gap+listWidth>space;
            int y=error.Bottom+gap;
            foreach (ComboBox list in new[]{mode,language})
            {
                if (list==mode && modes.Length==0) continue;
                Label label=list==mode ? modeLabel : languageLabel;
                int h=label.GetPreferredSize(new Size(space,0)).Height;
                list.SetBounds(stack ? left : left+labelWidth+gap,stack ? y+h+S(4) : y,
                    stack ? space : listWidth,list.PreferredHeight);
                label.SetBounds(left,stack ? y : y+(list.Height-h)/2,stack ? space : labelWidth,h);
                y=list.Bottom+gap;
            }

            return language.Bottom;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && body!=null) body.Dispose();
        }
    }
}
