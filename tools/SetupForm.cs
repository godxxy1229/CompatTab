using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CompatTab
{
    internal sealed class SetupForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
        internal static bool ScreenReaderPresent
        {
            get
            {
                const uint GetScreenReader = 0x0046;
                int enabled;
                return SystemParametersInfo(GetScreenReader, 0, out enabled, 0) && enabled != 0;
            }
        }

        static readonly bool Contrast = SystemInformation.HighContrast;
        static readonly Color Page = Contrast ? SystemColors.Window : Color.White;
        static readonly Color Bar = Contrast ? SystemColors.Window : Color.FromArgb(247, 249, 252);
        static readonly Color Ink = Contrast ? SystemColors.WindowText : Color.FromArgb(22, 35, 55);
        static readonly Color Muted = Contrast ? SystemColors.WindowText : Color.FromArgb(83, 98, 120);
        static readonly Color Line = Contrast ? SystemColors.WindowText : Color.FromArgb(215, 223, 234);
        static readonly Color Edge = Contrast ? SystemColors.WindowText : Color.FromArgb(134, 145, 163);
        static readonly Color Primary = Contrast ? SystemColors.Highlight : Color.FromArgb(35, 85, 204);
        static readonly Color PrimaryText = Contrast ? SystemColors.HighlightText : Color.White;
        static readonly Color Off = Contrast ? SystemColors.Control : Color.FromArgb(238, 240, 244);
        static readonly Color Good = Contrast ? SystemColors.WindowText : Color.FromArgb(25, 118, 83);
        static readonly Color Warning = Contrast ? SystemColors.WindowText : Color.FromArgb(198, 106, 0);

        enum LastAction { None, Installed, Removed }
        enum Mark { Ready, Done, Attention }

        readonly Installer installer;
        readonly bool askToRemove;
        readonly float scale;
        readonly Panel header, headerLine, line, barLine;
        readonly PictureBox logo, stateMark;
        readonly Label title, subtitle, stateTitle, stateDetail, ieHint, footer;
        readonly ComboBox languages;
        readonly CheckBox ieOption;
        readonly Button primary, remove, close, options;
        readonly Timer autoClose = new Timer { Interval = 2200 };
        Font body, bold, large;
        SetupText text;
        SetupStatus status;
        Mark mark;
        LastAction lastAction;
        SetupResult lastResult;
        bool busy, expanded;
        bool? ieChoice;

        internal SetupForm(Installer installer, int language, bool askToRemove)
        {
            this.installer = installer;
            this.askToRemove = askToRemove;
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(S(580), S(400));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            header = new Panel { BackColor = Page };
            headerLine = new Panel { BackColor = Line };
            logo = new PictureBox { SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Page, AccessibleRole = AccessibleRole.Graphic };
            title = MakeLabel(Ink, Page);
            title.Text = "CompatTab";
            subtitle = MakeLabel(Muted, Page);
            languages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            languages.Items.AddRange(SetupText.LanguageNames);
            header.Controls.AddRange(new Control[] { logo, title, subtitle, languages });

            stateMark = new PictureBox { BackColor = Page };
            stateMark.Paint += (sender, args) => DrawMark(args.Graphics);
            stateTitle = MakeLabel(Ink, Page);
            stateDetail = MakeLabel(Muted, Page);

            options = MakeButton(1);
            options.FlatAppearance.BorderSize = 0;
            options.ForeColor = Contrast ? SystemColors.WindowText : Primary;
            options.Click += (sender, args) => { expanded = !expanded; ShowStatus(); };
            ieOption = new CheckBox { TabIndex = 2, UseMnemonic = false };
            ieOption.Paint += (sender, args) => { if (Contrast && !ieOption.Enabled) DrawDisabledOption(args.Graphics); };
            ieHint = MakeLabel(Muted, Page);
            primary = MakeButton(0);
            primary.Click += (sender, args) => Run(true);
            remove = MakeButton(3);
            remove.Click += (sender, args) => ConfirmAndRemove();
            close = MakeButton(4);
            close.Click += (sender, args) => Close();
            line = new Panel { BackColor = Line };
            footer = MakeLabel(Muted, Page);
            barLine = new Panel { BackColor = Line };
            Controls.AddRange(new Control[]
            {
                options, ieOption, primary, remove, close, header, headerLine, stateMark, stateTitle, stateDetail, ieHint, line, footer, barLine
            });
            header.TabIndex = 5;
            autoClose.Tick += (sender, args) =>
            {
                autoClose.Stop();
                RefreshStatus();
                if (lastAction == LastAction.Installed) Close();
            };
            AcceptButton = primary;
            CancelButton = close;
            ShowApplicationIcon();

            status = ReadStatus();
            ieOption.Checked = status.DefaultIe11;
            ieOption.CheckedChanged += (sender, args) => ieChoice = ieOption.Checked;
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
            return new SetupButton { FlatStyle = FlatStyle.Flat, TabIndex = tabIndex, UseMnemonic = false };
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
            // The associated icon has one size. The resource also has a sharp one for the title bar.
            using (Stream file = Assembly.GetExecutingAssembly().GetManifestResourceStream("CompatTab.ico"))
                if (file != null) Icon = new Icon(file);
        }

        void ChangeLanguage(int language)
        {
            text = new SetupText(language);
            Font oldBody = body, oldBold = bold, oldLarge = large;
            body = new Font(text.FontName, 9f);
            bold = new Font(text.FontName, 12f, FontStyle.Bold);
            large = new Font(text.FontName, 15f, FontStyle.Bold);
            Font = body;
            title.Font = large;
            stateTitle.Font = bold;
            foreach (Font font in new[] { oldBody, oldBold, oldLarge }) if (font != null) font.Dispose();
            ShowStatus();
        }

        SetupStatus ReadStatus()
        {
            try { return installer.GetStatus(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ObjectDisposedException) { }
            return new SetupStatus { State = SetupState.Unavailable };
        }

        void FollowDefault()
        {
            ieOption.Checked = status.DefaultIe11;
            ieChoice = null;
        }

        void RefreshStatus()
        {
            if (busy) return;
            SetupStatus current = ReadStatus();
            if (current.State != status.State)
            {
                autoClose.Stop();
                lastAction = LastAction.None;
                ieChoice = null;
            }
            status = current;
            if (!ieChoice.HasValue) FollowDefault();
            ShowStatus();
        }

        void ShowStatus()
        {
            SuspendLayout();
            Text = text[SetupMessage.WindowTitle];
            subtitle.Text = text[SetupMessage.Subtitle];
            languages.AccessibleName = text[SetupMessage.Language];
            options.Text = (expanded ? "−  " : "+  ") + text[SetupMessage.Options];
            ieOption.Text = text[SetupMessage.IeOption];
            ieHint.Text = text[SetupMessage.IeHint];
            footer.Text = text[SetupMessage.Footer] + "\n" + installer.Folder;
            remove.Text = text[SetupMessage.Remove];
            close.Text = text[SetupMessage.Close];

            string installed = status.InstalledVersion == null ? "" : status.InstalledVersion.ToString(3);
            SetupMessage action = SetupMessage.Install;
            mark = Mark.Ready;
            switch (status.State)
            {
                case SetupState.Unavailable:
                    ShowState(text[SetupMessage.CheckFailed], text[SetupMessage.CheckAgain]);
                    mark = Mark.Attention;
                    break;
                case SetupState.Installed:
                    ShowState(text.Format(SetupMessage.InstalledTitle, installed), text[SetupMessage.InstalledDetail]);
                    action = SetupMessage.Reinstall;
                    mark = Mark.Done;
                    break;
                case SetupState.OlderInstalled:
                    ShowState(text.Format(SetupMessage.OlderTitle, installed, ReleaseInfo.Version), text[SetupMessage.OlderDetail]);
                    action = SetupMessage.Update;
                    break;
                case SetupState.NewerInstalled:
                    ShowState(text.Format(SetupMessage.NewerTitle, installed), text.Format(SetupMessage.NewerDetail, ReleaseInfo.Version));
                    mark = Mark.Attention;
                    break;
                case SetupState.NeedsRepair:
                    ShowState(text[SetupMessage.RepairTitle], text[SetupMessage.RepairDetail]);
                    action = SetupMessage.Repair;
                    mark = Mark.Attention;
                    break;
                case SetupState.OtherLocation:
                    ShowState(text[SetupMessage.OtherTitle], text.Format(SetupMessage.OtherDetail, status.RegisteredPath));
                    mark = Mark.Attention;
                    break;
                default:
                    ShowState(text.Format(SetupMessage.ReadyTitle, ReleaseInfo.Version), text[SetupMessage.ReadyDetail]);
                    break;
            }
            bool done = lastAction == LastAction.Installed && status.State == SetupState.Installed;
            if (done || lastAction == LastAction.Removed)
            {
                bool removed = lastAction == LastAction.Removed;
                string notes = text.Notes(lastResult);
                ShowState(text[removed ? SetupMessage.RemovedTitle : SetupMessage.DoneTitle],
                    text[removed ? SetupMessage.RemovedDetail : SetupMessage.DoneDetail] + (notes.Length > 0 ? "\n" + notes : ""));
                mark = Mark.Done;
            }
            stateMark.Invalidate();

            bool other = status.State == SetupState.OtherLocation, newer = status.State == SetupState.NewerInstalled;
            bool editable = !done && !newer && status.State != SetupState.Unavailable;
            bool canInstall = editable && !other;
            bool canRemove = editable && status.State != SetupState.NotInstalled && (!other || status.HasOwnItems);
            primary.Text = text[busy ? SetupMessage.Working : action];
            primary.Visible = canInstall;
            SetEnabled(primary, !busy && canInstall);
            remove.Visible = canRemove;
            SetEnabled(remove, !busy && canRemove);
            SetEnabled(close, !busy);
            close.AccessibleDescription = done ? stateTitle.Text + " " + stateDetail.Text : null;
            AcceptButton = canInstall ? primary : close;
            options.Visible = canInstall;
            options.Enabled = !busy && canInstall;
            line.Visible = ieOption.Visible = ieHint.Visible = footer.Visible = canInstall && expanded;
            ieOption.Enabled = !busy && canInstall;
            languages.Enabled = !busy;
            Arrange(canInstall);
            ResumeLayout(true);
        }

        void ShowState(string heading, string detail)
        {
            stateTitle.Text = heading;
            stateDetail.Text = detail;
        }

        void SetEnabled(Button button, bool enabled)
        {
            bool main = button == primary;
            button.Enabled = enabled;
            button.BackColor = !enabled ? Off : main ? Primary : Page;
            button.ForeColor = main ? PrimaryText : Ink;
            button.FlatAppearance.BorderColor = !enabled ? Line : main ? Primary : Edge;
            if (Contrast) return;       // Windows picks the hover colors that suit the theme.
            button.FlatAppearance.MouseOverBackColor = main ? Color.FromArgb(25, 65, 162) : Color.FromArgb(240, 243, 248);
            button.FlatAppearance.MouseDownBackColor = main ? Color.FromArgb(19, 51, 130) : Color.FromArgb(224, 235, 255);
        }

        // An arrow for a pending install or update, a check for a finished one, a warning sign for anything else.
        // The heading beside it says the same in words.
        void DrawMark(Graphics graphics)
        {
            Color color = mark == Mark.Done ? Good : mark == Mark.Attention ? Warning : Contrast ? Ink : Primary;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.ScaleTransform(stateMark.Width / 14f, stateMark.Height / 14f);
            using (var pen = new Pen(color, 2f))
            {
                if (mark == Mark.Done) graphics.DrawLines(pen, new[] { new PointF(1, 7), new PointF(5, 11), new PointF(13, 3) });
                else if (mark == Mark.Ready)
                {
                    graphics.DrawLine(pen, 7, 1, 7, 9);
                    graphics.DrawLines(pen, new[] { new PointF(3, 5), new PointF(7, 9), new PointF(11, 5) });
                    graphics.DrawLine(pen, 1, 13, 13, 13);
                }
                else using (var brush = new SolidBrush(color)) using (var cutout = new Pen(Page, 2f))
                {
                    graphics.FillPolygon(brush, new[] { new PointF(7, 0), new PointF(14, 13), new PointF(0, 13) });
                    graphics.DrawLine(cutout, 7, 4, 7, 8.5f);
                    graphics.DrawLine(cutout, 7, 9.5f, 7, 11.5f);
                }
            }
        }

        // Windows Forms draws a disabled check box label black on black in a dark contrast theme.
        // This replaces the label with one in the disabled text color of the theme.
        void DrawDisabledOption(Graphics graphics)
        {
            Rectangle area = ieOption.ClientRectangle;
            area.X = S(17);
            area.Width -= area.X;
            using (var brush = new SolidBrush(ieOption.BackColor)) graphics.FillRectangle(brush, area);
            TextRenderer.DrawText(graphics, ieOption.Text, ieOption.Font, area, SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // Text length differs by language, so positions follow the measured height of each block.
        // Marks and the check box start at the margin. All text of the page shares one column beside them.
        void Arrange(bool canInstall)
        {
            if (AutoScroll) AutoScrollPosition = Point.Empty;
            int pageWidth = S(580), margin = S(24), right = pageWidth - margin, hairline = Math.Max(1, S(1));

            // Windows supplies the icon at 32 px per 96 DPI. The same size here keeps it sharp.
            header.SetBounds(0, 0, pageWidth, S(80));
            headerLine.SetBounds(0, header.Bottom, pageWidth, hairline);
            logo.SetBounds(margin, S(24), S(32), S(32));
            int languageWidth = S(126), left = logo.Right + S(14);
            title.SetBounds(left - TextInset(title), S(14), right - languageWidth - S(12) - left, S(30));
            languages.SetBounds(right - languageWidth, title.Top + (title.Height - languages.Height) / 2, languageWidth, languages.Height);
            subtitle.SetBounds(left - TextInset(subtitle), S(45), right - left, S(20));

            int column = margin + S(20), width = right - column;
            int y = PlaceText(stateTitle, column, headerLine.Bottom + S(20), width) + S(4);
            stateMark.SetBounds(margin, stateTitle.Top + (stateTitle.Font.Height - S(14)) / 2, S(14), S(14));
            y = PlaceText(stateDetail, column, y, width) + S(12);
            if (canInstall)
            {
                options.SetBounds(column - S(8), y, TextRenderer.MeasureText(options.Text, body).Width + S(16), S(28));
                y = options.Bottom + S(10);
                if (expanded)
                {
                    line.SetBounds(margin, y, right - margin, hairline);
                    ieOption.SetBounds(margin, line.Bottom + S(14), right - margin, S(24));
                    y = PlaceText(ieHint, column, ieOption.Bottom + S(1), width) + S(14);
                    y = PlaceText(footer, column, y, width) + S(20);
                }
            }
            else y += S(12);

            barLine.SetBounds(0, y, pageWidth, hairline);
            y = barLine.Bottom + S(14);
            int height = S(32), gap = S(8);
            primary.SetBounds(margin, y, ButtonWidth(primary, 124), height);
            remove.SetBounds(canInstall ? primary.Right + gap : margin, y, ButtonWidth(remove, 92), height);
            int closeWidth = ButtonWidth(close, 92);
            close.SetBounds(right - closeWidth, y, closeWidth, height);
            FitPage(new Size(pageWidth, primary.Bottom + S(14)));
            Invalidate();
        }

        // Opening Options can push the buttons below the taskbar at high display scales.
        void FitPage(Size page)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Size frame = SizeFromClientSize(page);
            bool scroll = frame.Width > work.Width || frame.Height > work.Height;
            AutoScrollMinSize = scroll ? page : Size.Empty;
            AutoScroll = scroll;
            if (frame.Height > work.Height) frame.Width += SystemInformation.VerticalScrollBarWidth;
            if (frame.Width > work.Width) frame.Height += SystemInformation.HorizontalScrollBarHeight;
            Size = new Size(Math.Min(frame.Width, work.Width), Math.Min(frame.Height, work.Height));
            if (Visible && TopLevel)
                Location = new Point(Math.Max(work.Left, Math.Min(Left, work.Right - Width)),
                    Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }

        static int PlaceText(Label label, int x, int y, int width)
        {
            x -= TextInset(label);
            int height = label.GetPreferredSize(new Size(width, 0)).Height;
            label.SetBounds(x, y, width, height);
            return y + height;
        }

        // A label draws its text a sixth of the font height inside its left edge. Placing the label
        // that much further left lines up text of every size.
        static int TextInset(Label label) { return (int)Math.Ceiling(label.Font.Height / 6f); }

        int ButtonWidth(Button button, int minimum)
        {
            return Math.Max(S(minimum), TextRenderer.MeasureText(button.Text, button.Font).Width + S(28));
        }

        async void Run(bool installing)
        {
            if (busy || lastAction == LastAction.Installed || status.State == SetupState.Unavailable) return;
            bool? useIe11 = ieChoice;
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
                finally
                {
                    try
                    {
                        status = ReadStatus();
                        if (status.State == SetupState.Unavailable ||
                            (lastAction == LastAction.Installed && status.State != SetupState.Installed))
                            lastAction = LastAction.None;
                        if (lastAction == LastAction.Removed) expanded = false;
                        if (failure == null || !ieChoice.HasValue) FollowDefault();
                    }
                    finally { SetBusy(false); }
                }
                // Disabling the pressed button moved the keyboard focus to the language list.
                Button next = failure == null ? close : installing ? primary : remove;
                (next.Enabled ? next : close).Focus();
                if (lastAction == LastAction.Installed && text.Notes(lastResult).Length == 0 && !ScreenReaderPresent)
                    autoClose.Start();
            }
            while (failure != null && ShowFailure(failure) == DialogResult.Retry && status.State != SetupState.Unavailable);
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

        // The button bar is painted here so the buttons stay direct children of the window, next to the check box.
        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            using (var brush = new SolidBrush(Bar))
                args.Graphics.FillRectangle(brush, 0, barLine.Bottom, ClientSize.Width, ClientSize.Height - barLine.Bottom);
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
            autoClose.Dispose();
            if (logo.Image != null) logo.Image.Dispose();
            foreach (Font font in new[] { body, bold, large }) if (font != null) font.Dispose();
        }

        // Redraws the keyboard focus outline in the text color. The standard flat outline is hard to see on blue.
        sealed class SetupButton : Button
        {
            protected override void OnPaint(PaintEventArgs args)
            {
                base.OnPaint(args);
                if (!Focused || !ShowFocusCues) return;
                Rectangle area = ClientRectangle;
                area.Inflate(-5, -5);       // The same line as the standard outline.
                ControlPaint.DrawBorder(args.Graphics, area, ForeColor, ButtonBorderStyle.Solid);
            }
        }
    }
}
