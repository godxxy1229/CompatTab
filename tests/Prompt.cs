// Checks the text, layout and default answer of the site prompt. It never creates a window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace CompatTab
{
    // WindowFinder needs only these fields. This keeps the pipe protocol out of the test.
    internal sealed class Command { public int width=0, height=0, bar=0; }

    internal static class PromptCheck
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string First="http://intranet.example.co.kr", From="https://portal.example.co.kr", To="https://login.example.com:8443";
        static int count;

        static void Check(bool ok,string name)
        {
            count++;
            if (!ok) throw new Exception(name);
        }

        static T Field<T>(SitePrompt prompt,string name)
        {
            return (T)typeof(SitePrompt).GetField(name,Hidden).GetValue(prompt);
        }

        // Control.Visible is false until the window is shown. Read the control's own flag.
        static bool Shown(Control control)
        {
            return (bool)typeof(Control).GetMethod("GetState",Hidden).Invoke(control,new object[]{2});
        }

        static void Click(Button button)
        {
            typeof(Button).GetMethod("OnClick",Hidden).Invoke(button,new object[]{EventArgs.Empty});
        }

        // The longest host name that DNS allows, with a familiar name in front.
        static string Longest(string end)
        {
            string label=new string('a',61)+"1l.", start="accounts.example.com.";
            string middle=String.Concat(Enumerable.Repeat(label,4));
            return "https://"+start+middle.Substring(middle.Length-(253-start.Length-end.Length))+end+":65535";
        }

        static void Layout(float scale,Rectangle desktop,string initial,string from,string to,bool popup)
        {
            string name=Strings.Codes[Strings.Index]+" x"+scale+" "+desktop.Size+" "+to.Length+": ";
            using (var prompt=new SitePrompt(from,to,popup,initial))
            {
                prompt.Arrange(scale,desktop);
                Check(prompt.Width<=desktop.Width && prompt.Height<=desktop.Height,name+"fits the screen "+prompt.Size);
                Check(Field<Label>(prompt,"fromSite").Text==from && Field<Label>(prompt,"toSite").Text==to,name+"exact addresses");
                Check(Shown(Field<Label>(prompt,"firstSite"))==(initial!=null && initial!=from),name+"first site");
                Check(Shown(Field<Label>(prompt,"longSite"))==(to.Length>200),name+"long address hint");
                int bottom=0;
                foreach (Label label in prompt.Controls.OfType<Label>().Where(Shown).OrderBy(l=>l.Top))
                {
                    Check(label.Top>=bottom && label.Left>=0 && label.Right<=prompt.ClientSize.Width &&
                        label.Height>=label.GetPreferredSize(new Size(label.Width,0)).Height,name+"cut off or overlapping "+label.Text);
                    bottom=label.Bottom;
                }
                var bar=Field<Panel>(prompt,"bar");
                Button allow=Field<Button>(prompt,"allow"), cancel=Field<Button>(prompt,"cancel");
                Check(bar.Top>=bottom && bar.Bottom<=prompt.ClientSize.Height && allow.Left>=0 && allow.Right<cancel.Left &&
                    cancel.Right<=bar.Width && cancel.Bottom<=bar.Height,name+"buttons");
                Check(!prompt.IsHandleCreated,name+"no window");
            }
        }

        static void DefaultIsCancel()
        {
            using (var prompt=new SitePrompt(From,To,false))
            {
                Button allow=Field<Button>(prompt,"allow"), cancel=Field<Button>(prompt,"cancel");
                Check(prompt.AcceptButton==null && prompt.CancelButton==cancel && prompt.ActiveControl==cancel,"Cancel is the default");
                Check(!allow.Enabled && !allow.UseMnemonic,"Allow starts disabled, without an access key");
                Click(allow);
                Check(prompt.DialogResult==DialogResult.None,"an early click on Allow does nothing");
                Click(cancel);
                Check(prompt.DialogResult==DialogResult.Cancel,"Cancel refuses");
                Check(!prompt.IsHandleCreated,"no window");
            }
            using (var hidden=new Form())
                Check(!SitePrompt.Confirm(null,From,To,false) && !SitePrompt.Confirm(hidden,From,To,true,First),"no visible viewer refuses");
        }

        [STAThread]
        static int Main()
        {
            Application.SetCompatibleTextRenderingDefault(false);
            var screens=new Dictionary<Rectangle,float> {
                {new Rectangle(0,0,1024,560),1f}, {new Rectangle(0,0,1366,728),1f}, {new Rectangle(0,0,1366,720),1.25f},
                {new Rectangle(0,0,1920,1008),1.5f}, {new Rectangle(0,0,1920,996),1.75f}, {new Rectangle(0,0,3840,2016),3f}
            };
            try
            {
                foreach (string code in Strings.Codes)
                {
                    Strings.SetLanguage(code);
                    foreach (var screen in screens) foreach (bool popup in new[]{false,true})
                    {
                        Layout(screen.Value,screen.Key,null,From,To,popup);
                        Layout(screen.Value,screen.Key,From,From,To,popup);
                        Layout(screen.Value,screen.Key,First,From,To,popup);
                        Layout(screen.Value,screen.Key,Longest(".first.test"),Longest(".from.test"),Longest(".evil.test"),popup);
                    }
                }
                DefaultIsCancel();
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
            Console.WriteLine("Prompt checks passed: "+count);
            return 0;
        }
    }
}
