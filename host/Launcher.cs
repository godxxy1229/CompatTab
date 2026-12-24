using System;
using System.Drawing;
using System.Windows.Forms;

namespace CompatTab
{
    internal static class Launcher
    {
        public static Uri Prompt()
        {
            // Follow the Windows message font, including its accessibility text size.
            using (var font=new Font(SystemFonts.MessageBoxFont.FontFamily,Math.Max(10f,SystemFonts.MessageBoxFont.SizeInPoints)))
            using (var f = new Form {
                Text="CompatTab", Icon=AppIcon.Shared, StartPosition=FormStartPosition.CenterScreen, Font=font,
                FormBorderStyle=FormBorderStyle.FixedDialog, MinimizeBox=false, MaximizeBox=false,
                AutoScaleMode=AutoScaleMode.None, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink
            })
            {
                float scale;
                using (Graphics g=f.CreateGraphics()) scale=g.DpiX/96f;
                Func<int,int> px=value=>(int)Math.Round(value*scale);

                var address=new Label {AutoSize=true, Margin=new Padding(0,0,0,px(6)), TabIndex=0};
                var url=new TextBox {MaxLength=4096, Width=px(502), Margin=Padding.Empty, TabIndex=1};
                var note=new Label {AutoSize=true, MinimumSize=new Size(px(502),font.Height*2),
                    MaximumSize=new Size(px(502),0), Margin=new Padding(0,px(10),0,px(12)), TabIndex=2};
                var languageLabel=new Label {AutoSize=true, Anchor=AnchorStyles.Left, Margin=new Padding(0,0,px(8),0), TabIndex=3};
                var language=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList, Width=px(130),
                    Anchor=AnchorStyles.Left, Margin=Padding.Empty, TabIndex=4};
                var open=new Button {AutoSize=true, MinimumSize=new Size(px(120),px(35)),
                    Anchor=AnchorStyles.Right, Margin=Padding.Empty, TabIndex=5};

                var grid=new TableLayoutPanel {AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
                    ColumnCount=3, RowCount=4, Padding=new Padding(px(24),px(18),px(24),px(18))};
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                grid.Controls.Add(address,0,0); grid.SetColumnSpan(address,3);
                grid.Controls.Add(url,0,1); grid.SetColumnSpan(url,3);
                grid.Controls.Add(note,0,2); grid.SetColumnSpan(note,3);
                grid.Controls.Add(languageLabel,0,3);
                grid.Controls.Add(language,1,3);
                grid.Controls.Add(open,2,3);
                f.Controls.Add(grid);

                bool invalid=false;
                Action refresh=()=>{
                    address.Text=Strings.Address;
                    languageLabel.Text=Strings.Language;
                    open.Text=Strings.Open;
                    note.Text=invalid ? Strings.BadAddress : Strings.Trust;
                    note.ForeColor=invalid && !SystemInformation.HighContrast ? Color.Firebrick : SystemColors.ControlText;
                    url.AccessibleName=Strings.Address.Replace("(&A)","").Replace("&","");
                    url.AccessibleDescription=note.Text;
                    language.AccessibleName=Strings.Language.Replace("(&L)","").Replace("&","");
                };
                language.Items.AddRange(Strings.Names);
                language.SelectedIndex=Strings.Index;
                language.SelectedIndexChanged+=(s,e)=>{
                    Strings.SetLanguage(Strings.Codes[language.SelectedIndex]);
                    refresh();
                };
                refresh();

                Uri uri=null;
                open.Click+=(s,e)=>{
                    string value=url.Text.Trim();
                    if (!value.Contains("://")) value="http://"+value;
                    uri=Target.Parse(value,true);
                    if (uri==null) {
                        invalid=true;
                        refresh();
                        // Returning to the field makes screen readers announce the updated description.
                        url.Focus();
                        url.SelectAll();
                        return;
                    }
                    f.DialogResult=DialogResult.OK;
                };
                f.AcceptButton=open;
                f.ActiveControl=url;
                return f.ShowDialog()==DialogResult.OK ? uri : null;
            }
        }
    }
}
