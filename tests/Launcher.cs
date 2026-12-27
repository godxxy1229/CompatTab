// Build with host/Launcher.cs, AppIcon.cs, Strings.cs and Target.cs. No ShowDialog or window handles.
using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace CompatTab
{
    internal static class LauncherCheck
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        static int checks,layouts;

        static void Check(bool valid,string name)
        {
            if (!valid) throw new Exception(Strings.Codes[Strings.Index]+": "+name);
            checks++;
        }

        static Control[] Controls(Launcher dialog)
        {
            var fields=dialog.Controls.OfType<Panel>().Single();
            return dialog.Controls.Cast<Control>().Concat(fields.Controls.Cast<Control>()).ToArray();
        }

        static void Headless(Launcher dialog)
        {
            Check(!dialog.IsHandleCreated && Controls(dialog).All(c=>!c.IsHandleCreated),"no window handles");
        }

        // Visible also checks the parent, which stays hidden for the whole test.
        static bool Shown(Control c)
        {
            return (bool)typeof(Control).GetMethod("GetState",Hidden).Invoke(c,new object[]{2});
        }

        static void Click(IButtonControl button)
        {
            typeof(Button).GetMethod("OnClick",Hidden).Invoke(button,new object[]{EventArgs.Empty});
        }

        static void CheckLayout(Launcher dialog,Size area)
        {
            string name=area+" "+dialog.Size+" ";
            Check(dialog.Width<=area.Width && dialog.Height<=area.Height,name+"fits working area");
            Check(dialog.Font.Height>0 && !dialog.HorizontalScroll.Visible,name+"valid font and no horizontal scrolling");
            var visible=Controls(dialog).Where(Shown).ToArray();
            var fields=visible.OfType<Panel>().Single();
            var warning=visible.Single(c=>c.Text==Strings.Trust);
            var open=(Button)dialog.AcceptButton;
            var cancel=(Button)dialog.CancelButton;
            Check(!dialog.AutoScroll && fields.AutoScroll && !fields.HorizontalScroll.Visible,name+"only fields scroll vertically");
            Check(fields.Bottom<=warning.Top && warning.Bottom<=open.Top && warning.Parent==dialog &&
                open.Parent==dialog && cancel.Parent==dialog,name+"warning and actions outside the scroll area");
            foreach (Control control in visible)
            {
                string id=name+control.GetType().Name+" "+control.Bounds;
                if (control.Parent==dialog) Check(dialog.ClientRectangle.Contains(control.Bounds),id+" visible without scrolling");
                else Check(control.Left>=0 && control.Right<=fields.ClientSize.Width && control.Top>=0 &&
                    control.Bottom<=Math.Max(fields.ClientSize.Height,fields.AutoScrollMinSize.Height),id+" inside fields");
                Check(visible.All(other=>other==control || other.Parent!=control.Parent ||
                    !control.Bounds.IntersectsWith(other.Bounds)),id+" overlap");
                if (control is Label && control.Text.Length>0)
                    Check(control.Height>=control.GetPreferredSize(new Size(control.Width,0)).Height,id+" label clipped");
                if (control is Button)
                {
                    Size text=TextRenderer.MeasureText(control.Text,control.Font);
                    Check(control.Width>=text.Width && control.Height>=text.Height,id+" button clipped");
                }
                if (control is ComboBox || control is TextBox)
                    Check(control.Height>=control.Font.Height && control.Height<=fields.ClientSize.Height,id+" field clipped");
                if (control is ComboBox)
                    foreach (string item in ((ComboBox)control).Items)
                        Check(control.Width>=TextRenderer.MeasureText(item,control.Font).Width+SystemInformation.VerticalScrollBarWidth,id+" list clipped");
            }
            Headless(dialog);
            layouts++;
        }

        static void CheckTabs(Launcher dialog,params Control[] expected)
        {
            foreach (bool forward in new[]{true,false})
            {
                Control next=null;
                foreach (Control field in forward ? expected : expected.Reverse())
                {
                    do { next=dialog.GetNextControl(next,forward); }
                    while (next!=null && (!Shown(next) || !next.TabStop));
                    Check(next==field,(forward ? "Tab " : "Shift+Tab ")+field.AccessibleName);
                }
            }
        }

        static void CheckError(TextBox url,Label error,string expected)
        {
            Check(error.Text.EndsWith(expected,StringComparison.Ordinal) && expected.Length>0 &&
                url.AccessibleDescription.Contains(error.Text) && url.AccessibleDescription.Contains(Strings.Trust),
                "localized error and warning");
            if (SystemInformation.HighContrast)
                Check(error.Text.Contains(Strings.AddressError) && error.ForeColor==SystemColors.ControlText,"contrast error label");
        }

        static void CheckLanguageChange(Font font,float scale,Rectangle work,int[] modes)
        {
            Strings.SetLanguage("ko");
            using (var dialog=new Launcher(modes,0))
            {
                var controls=Controls(dialog);
                var language=controls.OfType<ComboBox>().OrderBy(c=>c.TabIndex).Last();
                var url=controls.OfType<TextBox>().Single();
                url.Text="two words";
                Click(dialog.AcceptButton);
                dialog.Arrange(scale,work,font);
                dialog.ActiveControl=language;
                float pixels=dialog.Font.Size;
                var bounds=controls.Select(c=>c.Bounds).ToArray();
                int korean=language.SelectedIndex;
                dialog.Location=new Point(work.Left+(work.Width-dialog.Width)/2,work.Bottom-dialog.Height);
                Point start=dialog.Location;
                language.SelectedIndex=Array.IndexOf(Strings.Codes,"ja");
                Check(dialog.Location==new Point(start.X,Math.Min(start.Y,work.Bottom-dialog.Height)),
                    "language change keeps actions on screen without recentering");
                CheckLayout(dialog,work.Size);
                Point moved=dialog.Location;
                language.SelectedIndex=korean;
                Check(dialog.Location==moved && work.Contains(dialog.Bounds),"keep a fitting window in place");
                Check(dialog.Font.Size==pixels && bounds.SequenceEqual(controls.Select(c=>c.Bounds)),
                    "returning to Korean restores font and layout");
                Check(dialog.ActiveControl==language && url.Text=="two words" && dialog.DialogResult==DialogResult.None,
                    "changing language keeps focus and does not submit");
                CheckLayout(dialog,work.Size);
            }
        }

        static void Exercise(int[] modes,Font system)
        {
            var area=new Size(1024,560);
            using (var dialog=new Launcher(modes,modes.Length==0 ? 0 : 9))
            {
                Headless(dialog);
                dialog.Arrange(1f,area,system);
                var controls=Controls(dialog);
                var url=controls.OfType<TextBox>().Single();
                var lists=controls.OfType<ComboBox>().OrderBy(c=>c.TabIndex).ToArray();
                ComboBox mode=lists[0], language=lists[1];
                var error=controls.OfType<Label>().Single(l=>l.LiveSetting==AutomationLiveSetting.Assertive);
                var open=(Button)dialog.AcceptButton;
                var cancel=(Button)dialog.CancelButton;
                Check(dialog.AccessibleRole==AccessibleRole.Dialog && dialog.ActiveControl==url,"address gets focus");
                Check(url.Text=="" && url.MaxLength>4096 && url.MaxLength<=8192 && url.AutoCompleteMode==AutoCompleteMode.None,"bounded private entry with overflow detection");
                Check(Shown(mode)==(modes.Length>0) && Shown(language),"mode availability");
                Check(mode.Items.Cast<string>().Skip(1).SequenceEqual(modes.Reverse().Select(n=>"IE "+n)),"mode order");
                Check(mode.SelectedIndex==(modes.Length==0 ? 0 : 2),"initial mode");
                if (modes.Length>0) CheckTabs(dialog,url,mode,language,open,cancel);
                else CheckTabs(dialog,url,language,open,cancel);
                Check(cancel.DialogResult==DialogResult.Cancel,"Escape cancels");
                foreach (Keys shortcut in new[]{Keys.Control|Keys.L,Keys.Alt|Keys.D})
                {
                    url.Text="intranet.example";
                    dialog.ActiveControl=language;
                    var args=new object[]{new Message(),shortcut};
                    Check((bool)typeof(Launcher).GetMethod("ProcessCmdKey",Hidden).Invoke(dialog,args) &&
                        dialog.ActiveControl==url && url.SelectionStart==0 && url.SelectionLength==url.Text.Length,"select address");
                }

                url.Text="two words";
                dialog.ActiveControl=open;
                Click(open);
                Check(dialog.DialogResult==DialogResult.None && dialog.ActiveControl==url &&
                    url.SelectionLength==url.Text.Length,"invalid entry stays selected");
                for (int i=0;i<Strings.Codes.Length;i++)
                {
                    language.SelectedIndex=i;
                    Check(Strings.Index==i && url.Text=="two words" && mode.SelectedIndex==(modes.Length==0 ? 0 : 2),"language preserves input");
                    CheckError(url,error,Strings.BadAddress);
                    Check(dialog.Controls.OfType<Label>().Any(l=>Shown(l) && l.Text==Strings.Trust) &&
                        open.AccessibleDescription==Strings.Trust,"warning remains");
                    Check(open.Text==Strings.Open && cancel.Text==Strings.Cancel && (string)mode.Items[0]==Strings.DefaultMode,"localized actions");
                    foreach (Control field in new Control[]{url,language,mode,open,cancel})
                        Check(!String.IsNullOrWhiteSpace(field.AccessibleName) && !field.AccessibleName.Contains("&"),"accessible name");
                    CheckLayout(dialog,area);
                    Rectangle before=open.Bounds;
                    url.Text="intranet.example";
                    Check(error.Text=="" && url.AccessibleDescription==Strings.Trust && open.Bounds==before &&
                        dialog.DialogResult==DialogResult.None,"editing clears only the error");
                    Check(Strings.EmptyAddress!=Strings.BadAddress && Strings.AddressError.Length>0,"distinct blank and invalid messages");
                    foreach (string blank in new[]{"","   "})
                    {
                        url.Text=blank;
                        Click(open);
                        CheckError(url,error,Strings.EmptyAddress);
                        Check(dialog.DialogResult==DialogResult.None && dialog.ActiveControl==url && open.Bounds==before,
                            "blank entry keeps focus and action position");
                    }
                    language.SelectedIndex=(i+1)%Strings.Codes.Length;
                    CheckError(url,error,Strings.EmptyAddress);
                    language.SelectedIndex=i;
                    foreach (string oversized in new[]{"http://office/".PadRight(url.MaxLength,'a'),"http://office/"+new string('가',460)})
                    {
                        url.Text=oversized;
                        Click(open);
                        CheckError(url,error,Strings.AddressTooLong);
                        Check(dialog.DialogResult==DialogResult.None && url.SelectionLength==url.Text.Length &&
                            open.Bounds==before,"oversized paste stays selected and never opens its prefix");
                    }
                    url.Text="two words";
                    Click(open);
                }
                if (modes.Length>0) mode.SelectedIndex=1;
                url.Text="https://intranet.example/"+new string('a',4000);
                Check(url.TextLength>4000 && dialog.DialogResult==DialogResult.None,"long address stays editable");
                url.Text=" intranet.example:8080/start?view=1#today ";
                Check(dialog.DialogResult==DialogResult.None,"no automatic open");
                Click(open);
                Uri target=(Uri)typeof(Launcher).GetField("target",Hidden).GetValue(dialog);
                Check(dialog.DialogResult==DialogResult.OK && target.OriginalString=="http://intranet.example:8080/start?view=1#today","manual address");
                Check((int)typeof(Launcher).GetProperty("SelectedMode",Hidden).GetValue(dialog,null)==(modes.Length==0 ? 0 : 11),"selected mode");
                Headless(dialog);
            }
        }

        [STAThread]
        static int Main()
        {
            try
            {
                Application.SetCompatibleTextRenderingDefault(false);
                using (Font system=SystemFonts.MessageBoxFont)
                using (Font large=new Font(system.FontFamily,16f))
                foreach (Font font in new[]{system,large})
                {
                    Exercise(new int[0],font);
                    Exercise(new[]{7,9,11},font);
                    CheckLanguageChange(font,1.25f,new Rectangle(0,0,320,480),new int[0]);
                    CheckLanguageChange(font,2.5f,new Rectangle(-800,-120,800,480),new[]{7,9,11});
                    foreach (string locale in Strings.Codes)
                    {
                        CheckSizes(locale,font,new int[0]);
                        CheckSizes(locale,font,new[]{7,8,9,10,11});
                    }
                }
                Console.WriteLine("PASS {0} checks, {1} layouts, {2} languages, system and 16pt, no window handles",checks,layouts,Strings.Codes.Length);
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void CheckSizes(string locale,Font font,int[] modes)
        {
            Strings.SetLanguage(locale);
            using (var dialog=new Launcher(modes,0))
            {
                var controls=Controls(dialog);
                var footer=dialog.Controls.Cast<Control>().Where(c=>!(c is Panel)).ToArray();
                var url=controls.OfType<TextBox>().Single();
                url.Text="two words";
                Click(dialog.AcceptButton);
                foreach (var sample in new[]{
                    new { Scale=1f, Area=new Size(1366,728) }, new { Scale=1f, Area=new Size(320,480) },
                    new { Scale=1.25f, Area=new Size(1280,688) }, new { Scale=1.5f, Area=new Size(640,480) },
                    new { Scale=1.75f, Area=new Size(800,480) }, new { Scale=2f, Area=new Size(768,720) },
                    new { Scale=2f, Area=new Size(1280,720) }, new { Scale=2f, Area=new Size(1024,560) },
                    new { Scale=2f, Area=new Size(640,480) }, new { Scale=2f, Area=new Size(320,480) },
                    new { Scale=2.5f, Area=new Size(640,480) }, new { Scale=2.5f, Area=new Size(1024,560) },
                    new { Scale=3f, Area=new Size(3840,2016) }, new { Scale=1f, Area=new Size(1024,560) }})
                {
                    dialog.Arrange(sample.Scale,sample.Area,font);
                    var bounds=controls.Select(c=>c.Bounds).ToArray();
                    dialog.Arrange(sample.Scale,sample.Area,font);
                    Check(bounds.SequenceEqual(controls.Select(c=>c.Bounds)),"repeat layout is stable");
                    CheckLayout(dialog,sample.Area);
                    var positions=footer.Select(c=>c.Bounds).ToArray();
                    url.Text="";
                    Check(positions.SequenceEqual(footer.Select(c=>c.Bounds)),"editing keeps the warning and buttons in place");
                    Click(dialog.AcceptButton);
                    Check(positions.SequenceEqual(footer.Select(c=>c.Bounds)),"blank error preserves the warning and button positions");
                    url.Text="two words";
                    Click(dialog.AcceptButton);
                }
                Click(dialog.CancelButton);
                Check(dialog.DialogResult==DialogResult.Cancel,"cancel");
                Headless(dialog);
            }
        }
    }
}
