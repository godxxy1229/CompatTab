using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CompatTab
{
    internal sealed class SetupForm : Form
    {
        static readonly bool Contrast = SystemInformation.HighContrast;
        static readonly Color Page = Contrast ? SystemColors.Window : Color.White;
        static readonly Color Ink = Contrast ? SystemColors.WindowText : Color.FromArgb(24, 39, 54);
        static readonly Color Muted = Contrast ? SystemColors.WindowText : Color.FromArgb(84, 97, 110);
        static readonly Color Header = Contrast ? SystemColors.Window : Color.FromArgb(15, 54, 80);
        static readonly Color HeaderTitle = Contrast ? SystemColors.WindowText : Color.White;
        static readonly Color HeaderText = Contrast ? SystemColors.WindowText : Color.FromArgb(190, 226, 220);
        static readonly Color Card = Contrast ? SystemColors.Window : Color.FromArgb(244, 247, 249);
        static readonly Color Line = Contrast ? SystemColors.WindowText : Color.FromArgb(222, 228, 233);
        static readonly Color Primary = Contrast ? SystemColors.Highlight : Color.FromArgb(15, 84, 112);
        static readonly Color PrimaryText = Contrast ? SystemColors.HighlightText : Color.White;
        static readonly Color Off = Contrast ? SystemColors.Control : Color.FromArgb(233, 237, 240);
        static readonly Color Good = Contrast ? SystemColors.WindowText : Color.FromArgb(14, 116, 92);
        static readonly Color Warning = Contrast ? SystemColors.WindowText : Color.FromArgb(166, 84, 0);

        enum LastAction { None, Installed, Removed }

        readonly Installer installer;
        readonly bool askToRemove;
        readonly float scale;
        readonly Panel header, card, accent, line;
        readonly PictureBox logo;
        readonly Label title, subtitle, stateTitle, stateDetail, ieHint, footer;
        readonly ComboBox languages;
        readonly CheckBox ieOption;
        readonly Button primary, remove, close;
        Font body, bold, large;
        SetupText text;
        SetupStatus status;
        LastAction lastAction;
        SetupResult lastResult;
        bool busy;

        internal SetupForm(Installer installer, int language, bool askToRemove)
        {
            this.installer = installer;
            this.askToRemove = askToRemove;
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(S(580), S(400));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            header = new Panel { BackColor = Header };
            logo = new PictureBox { SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Header, AccessibleRole = AccessibleRole.Graphic };
            title = MakeLabel(HeaderTitle, Header);
            title.Text = "CompatTab";
            subtitle = MakeLabel(HeaderText, Header);
            languages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, TabIndex = 4 };
            languages.Items.AddRange(SetupText.LanguageNames);
            header.Controls.AddRange(new Control[] { logo, title, subtitle, languages });

            card = new Panel { BackColor = Card };
            accent = new Panel();
            stateTitle = MakeLabel(Ink, Card);
            stateDetail = MakeLabel(Muted, Card);
            card.Controls.AddRange(new Control[] { accent, stateTitle, stateDetail });

            ieOption = new CheckBox { TabIndex = 0, UseMnemonic = false };
            ieHint = MakeLabel(Muted, Page);
            primary = MakeButton(1);
            primary.Click += (sender, args) => Run(true);
            remove = MakeButton(2);
            remove.Click += (sender, args) => ConfirmAndRemove();
            close = MakeButton(3);
            close.Click += (sender, args) => Close();
            line = new Panel { BackColor = Line };
            footer = MakeLabel(Muted, Page);
            Controls.AddRange(new Control[] { ieOption, primary, remove, close, header, card, ieHint, line, footer });
            header.TabIndex = 4;
            AcceptButton = primary;
            CancelButton = close;
            ShowApplicationIcon();

            status = installer.GetStatus();
            ieOption.Checked = status.State == SetupState.NotInstalled || status.HasIeMode;
            languages.SelectedIndex = language;
            languages.SelectedIndexChanged += (sender, args) => ChangeLanguage(languages.SelectedIndex);
            ChangeLanguage(language);
            ResumeLayout(false);

            Activated += (sender, args) => RefreshStatus();
        }

        int S(int value) { return (int)Math.Round(value * scale); }

        static Label MakeLabel(Color color, Color background)
        {
            return new Label { ForeColor = color, BackColor = background, UseMnemonic = false };
        }

        static Button MakeButton(int tabIndex)
        {
            return new Button { FlatStyle = FlatStyle.Flat, TabIndex = tabIndex, UseMnemonic = false };
        }

        void ShowApplicationIcon()
        {
            try
            {
                using (Icon icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                {
                    Icon = (Icon)icon.Clone();
                    logo.Image = icon.ToBitmap();
                }
            }
            catch (ArgumentException) { }       // A network path has no associated icon.
            catch (IOException) { }
        }

        void ChangeLanguage(int language)
        {
            text = new SetupText(language);
            Font oldBody = body, oldBold = bold, oldLarge = large;
            body = new Font(text.FontName, 9f);
            bold = new Font(text.FontName, 11f, FontStyle.Bold);
            large = new Font(text.FontName, 16f, FontStyle.Bold);
            Font = body;
            title.Font = large;
            stateTitle.Font = bold;
            foreach (Font font in new[] { oldBody, oldBold, oldLarge }) if (font != null) font.Dispose();
            ShowStatus();
        }

        void RefreshStatus()
        {
            if (busy) return;
            SetupStatus current = installer.GetStatus();
            if (current.State != status.State) lastAction = LastAction.None;
            status = current;
            ShowStatus();
        }

        void ShowStatus()
        {
            SuspendLayout();
            Text = text[SetupMessage.WindowTitle];
            subtitle.Text = text[SetupMessage.Subtitle];
            languages.AccessibleName = text[SetupMessage.Language];
            ieOption.Text = text[SetupMessage.IeOption];
            ieHint.Text = text[SetupMessage.IeHint];
            footer.Text = text[SetupMessage.Footer] + "\n" + installer.Folder;
            remove.Text = text[SetupMessage.Remove];
            close.Text = text[SetupMessage.Close];

            string installed = status.InstalledVersion == null ? "" : status.InstalledVersion.ToString(3);
            SetupMessage action = SetupMessage.Install;
            Color color = Primary;
            switch (status.State)
            {
                case SetupState.Installed:
                    ShowState(text.Format(SetupMessage.InstalledTitle, installed), text[SetupMessage.InstalledDetail]);
                    action = SetupMessage.Reinstall;
                    color = Good;
                    break;
                case SetupState.OlderInstalled:
                    ShowState(text.Format(SetupMessage.OlderTitle, installed, ReleaseInfo.Version), text[SetupMessage.OlderDetail]);
                    action = SetupMessage.Update;
                    break;
                case SetupState.NewerInstalled:
                    ShowState(text.Format(SetupMessage.NewerTitle, installed), text.Format(SetupMessage.NewerDetail, ReleaseInfo.Version));
                    color = Warning;
                    break;
                case SetupState.NeedsRepair:
                    ShowState(text[SetupMessage.RepairTitle], text[SetupMessage.RepairDetail]);
                    action = SetupMessage.Repair;
                    color = Warning;
                    break;
                case SetupState.OtherLocation:
                    ShowState(text[SetupMessage.OtherTitle], text.Format(SetupMessage.OtherDetail, status.RegisteredPath));
                    color = Warning;
                    break;
                default:
                    ShowState(text.Format(SetupMessage.ReadyTitle, ReleaseInfo.Version), text[SetupMessage.ReadyDetail]);
                    break;
            }
            if (lastAction != LastAction.None)
            {
                bool removed = lastAction == LastAction.Removed;
                string notes = text.Notes(lastResult);
                ShowState(removed ? text[SetupMessage.RemovedTitle] : stateTitle.Text,
                    text[removed ? SetupMessage.RemovedDetail : SetupMessage.DoneDetail] + (notes.Length > 0 ? "\n" + notes : ""));
                color = Good;
            }
            accent.BackColor = color;

            bool other = status.State == SetupState.OtherLocation, newer = status.State == SetupState.NewerInstalled;
            primary.Text = text[busy ? SetupMessage.Working : action];
            SetEnabled(primary, !busy && !other && !newer, Primary, PrimaryText);
            SetEnabled(remove, !busy && !newer && status.State != SetupState.NotInstalled && (!other || status.HasOwnItems), Page, Ink);
            SetEnabled(close, !busy, Page, Ink);
            ieOption.Enabled = !busy && !other && !newer;
            languages.Enabled = !busy;
            Arrange();
            ResumeLayout(true);
        }

        void ShowState(string heading, string detail)
        {
            stateTitle.Text = heading;
            stateDetail.Text = detail;
        }

        static void SetEnabled(Button button, bool enabled, Color background, Color foreground)
        {
            button.Enabled = enabled;
            button.BackColor = enabled ? background : Off;
            button.ForeColor = foreground;
            button.FlatAppearance.BorderColor = !enabled ? Line : background == Page ? Color.FromArgb(160, 172, 183) : background;
        }

        // Text length differs by language, so positions follow the measured height of each block.
        void Arrange()
        {
            int margin = S(24), width = ClientSize.Width - 2 * margin;

            header.SetBounds(0, 0, ClientSize.Width, S(92));
            logo.SetBounds(margin, S(26), S(40), S(40));
            int languageWidth = S(126), left = margin + S(54);
            languages.SetBounds(ClientSize.Width - margin - languageWidth, S(18), languageWidth, languages.Height);
            title.SetBounds(left, S(15), languages.Left - left - S(8), S(34));
            subtitle.SetBounds(left + S(2), S(53), ClientSize.Width - left - margin, S(22));

            int y = header.Bottom + S(20), inner = width - S(36);
            int cardY = PlaceText(stateTitle, S(20), S(14), inner) + S(4);
            cardY = PlaceText(stateDetail, S(20), cardY, inner) + S(14);
            card.SetBounds(margin, y, width, cardY);
            accent.SetBounds(0, 0, S(4), cardY);

            y = card.Bottom + S(16);
            ieOption.SetBounds(margin, y, width, S(24));
            y = PlaceText(ieHint, margin + S(17), ieOption.Bottom + S(2), width - S(17)) + S(20);

            int height = S(36), gap = S(8);
            primary.SetBounds(margin, y, ButtonWidth(primary, 124), height);
            remove.SetBounds(primary.Right + gap, y, ButtonWidth(remove, 92), height);
            int closeWidth = ButtonWidth(close, 92);
            close.SetBounds(ClientSize.Width - margin - closeWidth, y, closeWidth, height);

            line.SetBounds(margin, primary.Bottom + S(20), width, Math.Max(1, S(1)));
            y = PlaceText(footer, margin - S(3), line.Bottom + S(12), width + S(3)) + S(16);
            ClientSize = new Size(ClientSize.Width, y);
        }

        static int PlaceText(Label label, int x, int y, int width)
        {
            int height = label.GetPreferredSize(new Size(width, 0)).Height;
            label.SetBounds(x, y, width, height);
            return y + height;
        }

        int ButtonWidth(Button button, int minimum)
        {
            return Math.Max(S(minimum), TextRenderer.MeasureText(button.Text, button.Font).Width + S(28));
        }

        async void Run(bool installing)
        {
            if (busy) return;
            bool useIe11 = ieOption.Checked;
            SetupException failure;
            do
            {
                failure = null;
                SetBusy(true);
                try
                {
                    SetupResult result = await Task.Run(() => installing ? installer.Install(useIe11) : installer.Uninstall());
                    lastResult = result;
                    lastAction = installing ? LastAction.Installed : LastAction.Removed;
                }
                catch (SetupException error)
                {
                    failure = error;
                    lastAction = LastAction.None;
                }
                status = installer.GetStatus();
                SetBusy(false);
            }
            while (failure != null && ShowFailure(failure) == DialogResult.Retry);
            if (failure == null) close.Focus();
        }

        DialogResult ShowFailure(SetupException failure)
        {
            bool canRetry = failure.Code == SetupCode.AppRunning || failure.Code == SetupCode.SetupBusy;
            return MessageBox.Show(this, text.Describe(failure), Text,
                canRetry ? MessageBoxButtons.RetryCancel : MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void SetBusy(bool value)
        {
            busy = value;
            UseWaitCursor = value;
            ShowStatus();
        }

        void ConfirmAndRemove()
        {
            if (!remove.Enabled) return;
            if (MessageBox.Show(this, text[SetupMessage.ConfirmRemove], Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes) Run(false);
        }

        protected override void OnShown(EventArgs args)
        {
            base.OnShown(args);
            if (primary.Enabled) primary.Focus();
            if (askToRemove) BeginInvoke(new Action(ConfirmAndRemove));
        }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            // Let a running change finish or roll back before the process ends.
            if (busy && args.CloseReason == CloseReason.UserClosing) args.Cancel = true;
            base.OnFormClosing(args);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            if (logo.Image != null) logo.Image.Dispose();
            foreach (Font font in new[] { body, bold, large }) if (font != null) font.Dispose();
        }
    }
}
