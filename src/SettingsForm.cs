using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KeyLayer
{
    internal sealed class SettingsForm : Form
    {
        sealed class Item
        {
            public readonly int Value;
            public readonly string Text;
            public readonly string Code;
            public Item(int value, string text) { Value = value; Text = text; }
            public Item(string code, string text) { Code = code; Text = text; }
            public override string ToString() { return Text; }
        }

        static readonly string[,] Positions =
        {
            { "Auto", "Automatica (lontano dal cursore)" },
            { "BottomCenter", "In basso al centro" }, { "BottomLeft", "In basso a sinistra" }, { "BottomRight", "In basso a destra" },
            { "TopCenter", "In alto al centro" }, { "TopLeft", "In alto a sinistra" }, { "TopRight", "In alto a destra" },
            { "Center", "Al centro dello schermo" },
            { "LeftCenter", "A sinistra al centro" }, { "RightCenter", "A destra al centro" },
        };

        readonly AppConfig cfg;
        readonly RemapEngine engine;
        readonly Action changed;
        List<KeyCap> keys;
        readonly IntPtr hkl;
        readonly float dpi;

        KeyboardView kb;
        ListView list;
        Panel scroller;            // scrolls when the window is smaller than its content
        TableLayoutPanel root, mid, foot;
        GroupBox gbOpt;
        Label path;
        bool fitting, wideLayout;
        readonly Timer fitTimer = new Timer { Interval = 60 };
        Label lblSel, lblOpacity, lblScale, hint;
        ComboBox cbTarget, cbToggle, cbToggle2, cbPos, cbMode, cbMode2, cbProfile, cbProf1, cbProf2, cbKbd;
        const int OtherKey = -1;   // «Altro tasto…» in the switcher lists
        CheckBox chCtrl, chShift, chAlt, chWin, chAuto, chSticky, chBlock;
        RadioButton rbPlain, rbShift, rbCtrl;
        TextBox tbSeq, tbLabel;
        Button btAssign, btRemove, btCapture, btTest;
        TrackBar tbOpacity, tbScale;
        NumericUpDown nudMouse;
        int selected = -1;   // plain VK of the selected key
        int variant;         // 0, KeyNames.SrcShift or KeyNames.SrcCtrl
        bool loading;

        int CurKey { get { return selected | variant; } }

        // what the window does not dispose by itself (fonts, icon, tooltips, menu): released when it closes
        readonly List<IDisposable> owned = new List<IDisposable>();
        T Own<T>(T d) where T : IDisposable { if (d != null) owned.Add(d); return d; }

        public SettingsForm(AppConfig cfg, RemapEngine engine, Action changed)
        {
            this.cfg = cfg;
            this.engine = engine;
            this.changed = changed;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
            hkl = Native.GetKeyboardLayout(0);
            keys = KeyLayer.Layout.Build(cfg.KeyboardType, hkl);

            Text = "KeyLayer " + Application.ProductVersion + " – Impostazioni";
            Font = Own(new Font("Segoe UI", 9f));
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Own(Icon.ExtractAssociatedIcon(Application.ExecutablePath)); } catch (Exception) { }

            BuildUi();
            LoadOptions();
            RefreshProfiles();
            RefreshList();
            SelectKey(-1);

            // Start at the natural size (options beside the keyboard if the screen is wide enough),
            // never larger than the screen the window opens on.
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size frame = Size - ClientSize; // borders and title bar
            Size maxClient = wa.Size - frame;
            Arrange(CanBeWide(maxClient.Width - root.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth));
            root.PerformLayout();
            Size pref = root.PreferredSize;
            pref.Width += SystemInformation.VerticalScrollBarWidth; // FitToWindow always keeps room for it
            ClientSize = new Size(Math.Min(pref.Width, maxClient.Width), Math.Min(pref.Height, maxClient.Height));
            MinimumSize = new Size(S(480), S(360));
            // Refit once the size settles, not at every pixel of a drag (a full relayout takes tens of ms).
            fitTimer.Tick += delegate { fitTimer.Stop(); FitToWindow(); };
            Resize += delegate { fitTimer.Stop(); fitTimer.Start(); };
            FitToWindow();
        }

        int OptionsWidth() { return gbOpt.PreferredSize.Width + S(10); }

        /// <summary>Room for the options beside the keyboard and the profile / key editor block?</summary>
        bool CanBeWide(int availW)
        {
            int left = Math.Max(mid.PreferredSize.Width, KeyboardView.SizeFor(S(BaseUnit)).Width);
            return availW >= left + OptionsWidth();
        }

        /// <summary>Options below everything (narrow window) or in a column beside the keyboard (wide window).</summary>
        void Arrange(bool wide)
        {
            if (wide == wideLayout) return;
            wideLayout = wide;
            root.SuspendLayout();
            if (wide)
            {
                root.SetCellPosition(gbOpt, new TableLayoutPanelCellPosition(1, 1));
                root.SetRowSpan(gbOpt, 2);
                gbOpt.Margin = new Padding(S(10), 0, 0, S(10));
            }
            else
            {
                root.SetCellPosition(gbOpt, new TableLayoutPanelCellPosition(0, 3));
                root.SetRowSpan(gbOpt, 1);
                gbOpt.Margin = new Padding(0, 0, S(10), S(10));
            }
            root.ResumeLayout(true);
        }

        const float BaseUnit = 32f, MinUnit = 18f, MaxUnit = 64f;   // keyboard key size (96-dpi pixels)
        const int MinList = 110;                                    // remap list height (96-dpi pixels)

        /// <summary>
        /// The keyboard follows the window width (and shrinks if the height is short); the remap list takes
        /// the spare height. Below the minimum sizes the window scrolls.
        /// </summary>
        void FitToWindow()
        {
            if (fitting || root == null || WindowState == FormWindowState.Minimized) return;
            fitting = true;
            try
            {
                scroller.SuspendLayout();
                int availW = ClientSize.Width - root.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
                int availH = ClientSize.Height;
                SizeF one = KeyboardRenderer.Measure(1f);
                bool wide = CanBeWide(availW);
                Arrange(wide);
                int optW = wide ? OptionsWidth() : 0;
                availW -= optW; // the keyboard column

                // keyboard: as wide as the window allows; the height may stop it from growing, never shrink it
                // below its normal size (then the window scrolls)
                list.Height = S(MinList);
                root.PerformLayout();
                int other = root.PreferredSize.Height - kb.Height;
                float byW = (availW - 2) / one.Width;
                float byH = (availH - other - S(4)) / one.Height; // slack for the rounding of the keyboard size
                float unit = Math.Min(byW, Math.Max(byH, S(BaseUnit)));
                unit = Math.Max(S(MinUnit), Math.Min(S(MaxUnit), unit));
                kb.SetUnit(unit);

                int contentW = Math.Max(kb.Width, mid.PreferredSize.Width) + optW;
                hint.MaximumSize = new Size(contentW, 0);
                path.MaximumSize = new Size(Math.Max(S(120), contentW - S(330)), 0);
                foot.Width = contentW;

                // list: the spare height. Measured with a tall probe, because the list only adds height once
                // its column is taller than the key editor next to it.
                int probe = Math.Max(S(MinList), availH);
                list.Height = probe;
                root.PerformLayout();
                int excess = root.PreferredSize.Height - availH;
                list.Height = Math.Max(S(MinList), probe - excess - S(4)); // a little slack: no scrollbar for a few pixels
            }
            finally
            {
                scroller.ResumeLayout(true);
                // final check on the real sizes: a list a few pixels too tall must not cause a scrollbar
                int overflow = root.Height - scroller.ClientSize.Height;
                if (overflow > 0 && list.Height - overflow >= S(MinList))
                {
                    list.Height -= overflow;
                    scroller.PerformLayout();
                }
                fitting = false;
            }
        }

        int S(float px) { return (int)Math.Round(px * dpi / 96f); }

        Button Btn(string text, Action onClick)
        {
            var b = new Button { Text = text, AutoSize = true, UseVisualStyleBackColor = true, Padding = new Padding(S(4), S(1), S(4), S(1)) };
            b.Click += delegate { onClick(); };
            return b;
        }

        static FlowLayoutPanel Flow(FlowDirection dir)
        {
            return new FlowLayoutPanel { FlowDirection = dir, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        }

        GroupBox Group(string title, Control content)
        {
            var gb = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(S(8), S(4), S(8), S(8)), Margin = new Padding(0, 0, S(10), S(10)) };
            content.Dock = DockStyle.Fill;
            gb.Controls.Add(content);
            return gb;
        }

        void BuildUi()
        {
            scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            Controls.Add(scroller);
            // rows: hint / keyboard / profiles+editor / options (narrow window) / footer.
            // A wide window moves the options to column 1, next to the keyboard (see Arrange).
            root = new TableLayoutPanel { ColumnCount = 2, RowCount = 5, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(S(12)), Margin = Padding.Empty };
            scroller.Controls.Add(root);

            kb = new KeyboardView(keys, S(BaseUnit));
            kb.State.Map = cfg.Remap;
            kb.State.ToggleVk = cfg.ToggleVk;
            kb.State.Hkl = hkl;
            kb.State.Background = Color.FromArgb(255, 24, 24, 28);
            kb.State.StrictVariant = true;
            kb.State.ProfileName = cfg.Active.Name;
            kb.KeyClicked = SelectKey;
            kb.Margin = new Padding(0, 0, 0, S(10));

            hint = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(kb.Width, 0),
                Margin = new Padding(0, 0, 0, S(8)),
            };
            UpdateHint();
            root.Controls.Add(hint, 0, 0);
            root.SetColumnSpan(hint, 2);
            root.Controls.Add(kb, 0, 1);

            mid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            root.Controls.Add(mid, 0, 2);

            // --- Profile + remap list ---
            var left = Flow(FlowDirection.TopDown);
            var pr = Flow(FlowDirection.LeftToRight);
            pr.Controls.Add(new Label { AutoSize = true, Text = "Profilo:", Margin = new Padding(0, S(7), S(4), 0) });
            cbProfile = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(165), Margin = new Padding(0, S(3), S(6), 0) };
            cbProfile.SelectedIndexChanged += delegate
            {
                if (loading || cbProfile.SelectedItem == null) return;
                cfg.ActiveProfileName = cbProfile.SelectedItem.ToString();
                Changed();
                SelectKey(selected);
            };
            pr.Controls.Add(cbProfile);
            var templateMenu = Own(new ContextMenuStrip());
            foreach (string t in ProfileTemplates.Names)
            {
                string name = t;
                templateMenu.Items.Add(ProfileTemplates.Description(name), null, delegate { LoadTemplate(name); });
            }
            Button btTemplates = null;
            btTemplates = Btn("Carica profilo pronto ▾", delegate { templateMenu.Show(btTemplates, new Point(0, btTemplates.Height)); });
            pr.Controls.Add(btTemplates);
            left.Controls.Add(pr);
            var pb = Flow(FlowDirection.LeftToRight);
            pb.Controls.Add(Btn("Nuovo…", NewProfile));
            pb.Controls.Add(Btn("Rinomina…", RenameProfile));
            pb.Controls.Add(Btn("Elimina", DeleteProfile));
            pb.Controls.Add(Btn("Svuota", delegate
            {
                if (cfg.Remap.Count == 0) return;
                if (MessageBox.Show(this, "Rimuovere tutte le rimappature del profilo «" + cfg.Active.Name + "»?", "KeyLayer",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                cfg.Remap.Clear(); Changed(); SelectKey(selected);
            }));
            left.Controls.Add(pb);
            var tip = Own(new ToolTip());
            tip.SetToolTip(cbProfile, "Il profilo che stai modificando qui sotto.\n" +
                                      "Quale profilo attiva ciascun tasto si sceglie in Opzioni (Layer 1 e Layer 2).");

            list = new ListView
            {
                View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, Size = new Size(S(340), S(180)), Margin = new Padding(0, S(6), 0, S(2)),
            };
            list.Columns.Add("Tasto", S(90));
            list.Columns.Add("Diventa", S(226));
            list.SelectedIndexChanged += delegate
            {
                if (loading || list.SelectedItems.Count != 1) return;
                int key = (int)list.SelectedItems[0].Tag;
                SetVariant(key & KeyNames.SrcMask);
                SelectKey(key & 0xFFFF);
            };
            left.Controls.Add(list);
            mid.Controls.Add(Group("Profili e rimappature", left), 0, 0);

            // --- Key editor ---
            var right = Flow(FlowDirection.TopDown);
            lblSel = new Label { AutoSize = true, Font = Own(new Font("Segoe UI", 10.5f, FontStyle.Bold)), Margin = new Padding(0, S(4), 0, S(6)), MaximumSize = new Size(S(280), 0) };
            right.Controls.Add(lblSel);
            btCapture = Btn("Premi un tasto…", StartCapture);
            right.Controls.Add(btCapture);
            var vr = Flow(FlowDirection.LeftToRight);
            vr.Margin = new Padding(0, S(6), 0, 0);
            rbPlain = new RadioButton { Text = "da solo", AutoSize = true, Checked = true };
            rbShift = new RadioButton { Text = "con Shift", AutoSize = true };
            rbCtrl = new RadioButton { Text = "con Ctrl", AutoSize = true };
            foreach (RadioButton rb in new[] { rbPlain, rbShift, rbCtrl })
            {
                rb.CheckedChanged += delegate (object s, EventArgs e)
                {
                    if (loading || !((RadioButton)s).Checked) return;
                    variant = rbShift.Checked ? KeyNames.SrcShift : rbCtrl.Checked ? KeyNames.SrcCtrl : 0;
                    kb.State.Variant = variant;
                    kb.Invalidate();
                    SelectKey(selected);
                };
                vr.Controls.Add(rb);
            }
            right.Controls.Add(vr);
            right.Controls.Add(new Label { AutoSize = true, Text = "Diventa:", Margin = new Padding(0, S(8), 0, S(2)) });
            cbTarget = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(270), MaxDropDownItems = 22, Margin = new Padding(0, 0, 0, S(4)) };
            FillTargets();
            cbTarget.SelectionChangeCommitted += delegate { tbSeq.Text = ""; }; // a single key replaces a sequence
            right.Controls.Add(cbTarget);
            var mods = Flow(FlowDirection.LeftToRight);
            mods.Controls.Add(new Label { AutoSize = true, Text = "con:", Margin = new Padding(0, S(5), S(4), 0) });
            chCtrl = new CheckBox { Text = "Ctrl", AutoSize = true };
            chShift = new CheckBox { Text = "Shift", AutoSize = true };
            chAlt = new CheckBox { Text = "Alt", AutoSize = true };
            chWin = new CheckBox { Text = "Win", AutoSize = true };
            mods.Controls.AddRange(new Control[] { chCtrl, chShift, chAlt, chWin });
            right.Controls.Add(mods);
            right.Controls.Add(new Label { AutoSize = true, Text = "oppure una sequenza di tasti:", Margin = new Padding(0, S(8), 0, S(2)) });
            tbSeq = new TextBox { Width = S(270) };
            tbSeq.HandleCreated += delegate
            {
                // grey hint inside the empty box (EM_SETCUEBANNER)
                Native.SendMessage(tbSeq.Handle, 0x1501, (IntPtr)1, "es. End, Enter   •   LayerOff = esci dal layer");
            };
            right.Controls.Add(tbSeq);
            var lr = Flow(FlowDirection.LeftToRight);
            lr.Margin = new Padding(0, S(6), 0, 0);
            lr.Controls.Add(new Label { AutoSize = true, Text = "Etichetta sul tasto:", Margin = new Padding(0, S(4), S(4), 0) });
            tbLabel = new TextBox { Width = S(110) };
            lr.Controls.Add(tbLabel);
            right.Controls.Add(lr);
            var eb = Flow(FlowDirection.LeftToRight);
            eb.Margin = new Padding(0, S(8), 0, 0);
            btAssign = Btn("Assegna", Assign);
            btRemove = Btn("Rimuovi", delegate { if (selected > 0) { cfg.Remap.Remove(CurKey); Changed(); SelectKey(selected); } });
            eb.Controls.Add(btAssign);
            eb.Controls.Add(btRemove);
            right.Controls.Add(eb);
            mid.Controls.Add(Group("Tasto selezionato", right), 1, 0);

            // --- Options ---
            var opt = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            // the two layer keys: key + gesture, and the profile each one switches on
            cbToggle = SwitcherCombo(false, 1);
            cbToggle2 = SwitcherCombo(true, 2);
            cbMode = ModeCombo(1);
            cbMode2 = ModeCombo(2);
            cbProf1 = LayerProfileCombo(1);
            cbProf2 = LayerProfileCombo(2);
            chSticky = new CheckBox { Text = "Disattiva «Tasti permanenti» mentre KeyLayer è attivo", AutoSize = true, Margin = new Padding(0, S(6), 0, 0) };
            chSticky.CheckedChanged += delegate
            {
                if (loading) return;
                cfg.DisableStickyKeys = chSticky.Checked;
                changed();
            };
            chBlock = new CheckBox { Text = "Con il layer attivo blocca i tasti non rimappati (in rosso nell'overlay)", AutoSize = true, Margin = new Padding(0, S(6), 0, 0) };
            chBlock.CheckedChanged += delegate
            {
                if (loading) return;
                cfg.BlockUnmapped = chBlock.Checked;
                changed();
                UpdateHint();
            };
            cbPos = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(250) };
            for (int i = 0; i < Positions.GetLength(0); i++) cbPos.Items.Add(new Item(Positions[i, 0], Positions[i, 1]));
            cbPos.SelectedIndexChanged += delegate
            {
                if (loading) return;
                var it = cbPos.SelectedItem as Item;
                if (it != null) { cfg.Position = it.Code; changed(); }
            };
            cbKbd = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(250) };
            for (int i = 0; i < KeyLayer.Layout.Types.GetLength(0); i++)
                cbKbd.Items.Add(new Item(KeyLayer.Layout.Types[i, 0], KeyLayer.Layout.Types[i, 1]));
            cbKbd.SelectedIndexChanged += delegate
            {
                if (loading) return;
                var it = cbKbd.SelectedItem as Item;
                if (it == null) return;
                cfg.KeyboardType = it.Code;
                changed();
                // redraw the keyboard here too, with the new shape and labels
                keys = KeyLayer.Layout.Build(cfg.KeyboardType, hkl);
                kb.Keys = keys;
                kb.Invalidate();
            };
            tbOpacity = new TrackBar { Minimum = 30, Maximum = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10, Width = S(200), AutoSize = false, Height = S(30) };
            lblOpacity = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            tbOpacity.ValueChanged += delegate
            {
                lblOpacity.Text = tbOpacity.Value + " %";
                if (!loading) { cfg.Opacity = tbOpacity.Value; changed(); }
            };
            tbScale = new TrackBar { Minimum = 50, Maximum = 200, TickFrequency = 25, SmallChange = 10, LargeChange = 25, Width = S(200), AutoSize = false, Height = S(30) };
            lblScale = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            tbScale.ValueChanged += delegate
            {
                lblScale.Text = tbScale.Value + " %";
                if (!loading) { cfg.Scale = tbScale.Value; changed(); }
            };
            chAuto = new CheckBox { Text = "Avvia con Windows", AutoSize = true, Margin = new Padding(0, S(6), 0, 0) };
            var optTip = Own(new ToolTip());
            optTip.SetToolTip(chSticky, "Disattiva i «Tasti permanenti» e la scorciatoia di «Filtro tasti» finché KeyLayer è in esecuzione;\nall'uscita vengono ripristinati.");
            optTip.SetToolTip(chAuto, "Aggiunge KeyLayer all'avvio di Windows (registro utente). Togli la spunta per rimuoverlo.");
            chAuto.CheckedChanged += delegate
            {
                if (loading) return;
                try { Autostart.Set(chAuto.Checked); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };

            AddRow(opt, "Layer 1 – tasto:", KeyRow(cbToggle, cbMode), null);
            AddRow(opt, "Layer 1 – profilo:", cbProf1, null);
            AddRow(opt, "Layer 2 – tasto:", KeyRow(cbToggle2, cbMode2), null);
            AddRow(opt, "Layer 2 – profilo:", cbProf2, null);
            const string layerTip = "Ogni tasto attiva il suo profilo, qualunque sia il profilo che stai modificando.\n" +
                                    "Un solo layer è attivo alla volta: il tasto dell'altro layer passa al suo profilo.\n" +
                                    "«Tieni premuto»: il layer resta attivo finché tieni premuto il tasto.\n" +
                                    "«Doppio tocco»: due tocchi rapidi lo accendono, altri due lo spengono.";
            foreach (Control c in new Control[] { cbToggle, cbToggle2, cbMode, cbMode2, cbProf1, cbProf2 })
                optTip.SetToolTip(c, layerTip);
            AddRow(opt, "Posizione overlay:", cbPos, null);
            AddRow(opt, "Tastiera disegnata:", cbKbd, null);
            optTip.SetToolTip(cbKbd, "Forma (ISO europea o ANSI americana) e scritte dei tasti nell'overlay e qui sopra.\n" +
                                     "Cambia solo il disegno: i tasti rimappati restano quelli fisici.");
            AddRow(opt, "Opacità overlay:", tbOpacity, lblOpacity);
            AddRow(opt, "Dimensione overlay:", tbScale, lblScale);

            // pointer slowdown while the layer is on
            var mouseRow = Flow(FlowDirection.LeftToRight);
            nudMouse = new NumericUpDown { Minimum = 0, Maximum = 90, Increment = 5, Width = S(64), Margin = new Padding(0, S(2), S(6), 0) };
            nudMouse.ValueChanged += delegate
            {
                if (loading) return;
                cfg.MouseSlowdown = (int)nudMouse.Value;
                changed();
            };
            mouseRow.Controls.Add(nudMouse);
            mouseRow.Controls.Add(new Label { AutoSize = true, Text = "% più lento  (0 = velocità normale)", Margin = new Padding(0, S(5), 0, 0) });
            AddRow(opt, "Mouse con layer attivo:", mouseRow, null);
            optTip.SetToolTip(nudMouse, "Mentre il layer è attivo il puntatore percorre solo una parte di ogni movimento,\n" +
                                        "come se il mouse avesse meno DPI. Penne e touch non vengono rallentati.");
            optTip.SetToolTip(chBlock, "Mentre il layer è attivo, i tasti che non sono rimappati non arrivano ai programmi e il layer resta attivo.\n" +
                                       "Shift, Ctrl, Alt, Win e i tasti di attivazione funzionano sempre. Togli la spunta per farli funzionare normalmente.");
            foreach (CheckBox cb in new[] { chBlock, chSticky, chAuto })
            {
                opt.Controls.Add(cb, 0, opt.RowCount);
                opt.SetColumnSpan(cb, 3);
                opt.RowCount++;
            }
            gbOpt = Group("Opzioni", opt);
            root.Controls.Add(gbOpt, 0, 3);

            // --- Footer ---
            foot = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Width = kb.Width };
            path = new Label
            {
                AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left,
                MaximumSize = new Size(kb.Width - S(330), 0),
                Text = "KeyLayer " + Application.ProductVersion + "  ·  config: KeyLayer.ini (cartella del programma)",
            };
            var fb = Flow(FlowDirection.LeftToRight);
            fb.Anchor = AnchorStyles.Right;
            btTest = Btn("Mostra overlay", delegate { if (engine.Enabled) engine.SetActive(!engine.Active); });
            fb.Controls.Add(btTest);
            fb.Controls.Add(Btn("Apri cartella", TrayApp.OpenProgramFolder));
            fb.Controls.Add(Btn("Chiudi", Close));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Controls.Add(path, 0, 0);
            foot.Controls.Add(fb, 1, 0);
            foot.AutoSize = false;
            foot.Size = new Size(kb.Width, Math.Max(path.PreferredSize.Height, fb.PreferredSize.Height) + S(4));
            root.Controls.Add(foot, 0, 4);
            root.SetColumnSpan(foot, 2);
            OnLayerChanged(engine.Active);
        }

        void AddRow(TableLayoutPanel t, string label, Control c, Control extra)
        {
            int r = t.RowCount;
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, S(4), S(10), S(4)) }, 0, r);
            c.Anchor = AnchorStyles.Left;
            t.Controls.Add(c, 1, r);
            if (extra != null) t.Controls.Add(extra, 2, r);
            t.RowCount = r + 1;
        }

        void AddTarget(HashSet<int> seen, int vk, string text)
        {
            if (vk != 0 && !seen.Add(vk)) return;
            cbTarget.Items.Add(new Item(vk, text));
        }

        void FillTargets()
        {
            var seen = new HashSet<int>();
            AddTarget(seen, 0, "— Nessuno (disattiva il tasto) —");
            AddTarget(seen, KeyNames.LayerOff, "Esci dal layer  (come «i» in Vim)");
            AddTarget(seen, KeyNames.MoveOverlay, "Sposta l'overlay  (sopra → destra → sotto → sinistra)");
            AddTarget(seen, 0x26, "↑  Freccia su");
            AddTarget(seen, 0x28, "↓  Freccia giù");
            AddTarget(seen, 0x25, "←  Freccia sinistra");
            AddTarget(seen, 0x27, "→  Freccia destra");
            AddTarget(seen, 0x24, "Home  (inizio riga)");
            AddTarget(seen, 0x23, "Fine  (End)");
            AddTarget(seen, 0x21, "Pagina su");
            AddTarget(seen, 0x22, "Pagina giù");
            AddTarget(seen, 0x08, "Backspace");
            AddTarget(seen, 0x2E, "Canc  (Delete)");
            AddTarget(seen, 0x2D, "Ins");
            AddTarget(seen, 0x0D, "Invio");
            AddTarget(seen, 0x1B, "Esc");
            AddTarget(seen, 0x09, "Tab");
            AddTarget(seen, 0x20, "Spazio");
            AddTarget(seen, 0xA0, "Shift sinistro");
            AddTarget(seen, 0xA1, "Shift destro");
            AddTarget(seen, 0xA2, "Ctrl sinistro");
            AddTarget(seen, 0xA3, "Ctrl destro");
            AddTarget(seen, 0xA4, "Alt");
            AddTarget(seen, 0xA5, "AltGr");
            AddTarget(seen, 0x5B, "Win");
            AddTarget(seen, 0x5D, "Menu contestuale");
            AddTarget(seen, 0x14, "Bloc Maiusc");
            AddTarget(seen, 0x90, "Bloc Num");
            AddTarget(seen, 0x91, "Bloc Scorr");
            AddTarget(seen, 0x2C, "Stamp");
            AddTarget(seen, 0x13, "Pausa");
            AddTarget(seen, 0xAF, "Volume +");
            AddTarget(seen, 0xAE, "Volume −");
            AddTarget(seen, 0xAD, "Volume muto");
            AddTarget(seen, 0xB3, "Play / Pausa");
            AddTarget(seen, 0xB0, "Traccia successiva");
            AddTarget(seen, 0xB1, "Traccia precedente");
            AddTarget(seen, 0xB2, "Stop");
            AddTarget(seen, 0xA6, "Browser: indietro");
            AddTarget(seen, 0xA7, "Browser: avanti");
            for (int i = 1; i <= 24; i++) AddTarget(seen, 0x6F + i, "F" + i);
            for (char c = 'A'; c <= 'Z'; c++) AddTarget(seen, c, "Lettera " + c);
            for (char c = '0'; c <= '9'; c++) AddTarget(seen, c, "Numero " + c);
            foreach (KeyCap k in keys)
                if (k.Vk != 0) AddTarget(seen, k.Vk, "Tasto  " + KeyNames.Label(k.Vk, hkl) + "   (" + KeyNames.Name(k.Vk) + ")");
            for (int i = 0; i <= 9; i++) AddTarget(seen, 0x60 + i, "Tastierino " + i);
        }

        void SelectTarget(int vk)
        {
            foreach (object o in cbTarget.Items)
            {
                var it = (Item)o;
                if (it.Value == vk) { cbTarget.SelectedItem = it; return; }
            }
            var added = new Item(vk, KeyNames.Name(vk));
            cbTarget.Items.Add(added);
            cbTarget.SelectedItem = added;
        }

        // ---------------------------------------------------------------- switchers (layer 1 and layer 2)

        int LayerVk(int layer) { return layer == 2 ? cfg.Toggle2Vk : cfg.ToggleVk; }

        ComboBox SwitcherCombo(bool withNone, int layer)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(140), MaxDropDownItems = 20, Margin = new Padding(0, 0, S(6), 0) };
            FillSwitcherChoices(cb, withNone);
            cb.SelectionChangeCommitted += delegate
            {
                var it = cb.SelectedItem as Item;
                if (it == null) return;
                if (it.Value == OtherKey)
                    CaptureSwitcher(delegate (int vk) { SetLayerKey(layer, vk); }, delegate { SelectSwitcher(cb, LayerVk(layer)); });
                else SetLayerKey(layer, it.Value);
            };
            return cb;
        }

        ComboBox ModeCombo(int layer)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(120), Margin = Padding.Empty };
            foreach (ActivationMode m in new[] { ActivationMode.DoubleTap, ActivationMode.Hold, ActivationMode.SingleTap })
                cb.Items.Add(new Item((int)m, AppConfig.ModeShortName(m)));
            cb.SelectedIndexChanged += delegate
            {
                if (loading) return;
                var it = cb.SelectedItem as Item;
                if (it == null) return;
                if (layer == 2) cfg.Mode2 = (ActivationMode)it.Value;
                else cfg.Mode = (ActivationMode)it.Value;
                changed();
                UpdateHint();
            };
            return cb;
        }

        ComboBox LayerProfileCombo(int layer)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(266) };
            cb.SelectedIndexChanged += delegate
            {
                if (loading || cb.SelectedItem == null) return;
                if (layer == 2) cfg.Toggle2ProfileName = cb.SelectedItem.ToString();
                else cfg.ToggleProfileName = cb.SelectedItem.ToString();
                changed();
                UpdateHint();
            };
            return cb;
        }

        Control KeyRow(ComboBox key, ComboBox mode)
        {
            var f = Flow(FlowDirection.LeftToRight);
            f.Controls.Add(key);
            f.Controls.Add(mode);
            return f;
        }

        void FillSwitcherChoices(ComboBox cb, bool withNone)
        {
            if (withNone) cb.Items.Add(new Item(0, "Nessuno"));
            foreach (int vk in AppConfig.ToggleChoices) cb.Items.Add(new Item(vk, AppConfig.ToggleName(vk)));
            cb.Items.Add(new Item(OtherKey, "Altro tasto… (premilo)"));
        }

        /// <summary>Shows vk in a switcher list, adding it before «Altro tasto…» if it is not one of the usual keys.</summary>
        void SelectSwitcher(ComboBox cb, int vk)
        {
            bool was = loading;
            loading = true;
            foreach (object o in cb.Items)
                if (((Item)o).Value == vk) { cb.SelectedItem = o; loading = was; return; }
            var it = new Item(vk, AppConfig.ToggleName(vk));
            cb.Items.Insert(cb.Items.Count - 1, it);
            cb.SelectedItem = it;
            loading = was;
        }

        /// <summary>One «press a key» at a time: a second one would replace the first, which would never finish.</summary>
        void SetCaptureUi(bool enabled)
        {
            cbToggle.Enabled = cbToggle2.Enabled = btCapture.Enabled = enabled;
        }

        /// <summary>«Altro tasto…»: the next key pressed becomes the switcher.</summary>
        void CaptureSwitcher(Action<int> apply, Action cancel)
        {
            hint.Text = "Premi ora il tasto da usare per attivare il layer (per esempio un tasto funzione)…";
            hint.ForeColor = Color.DarkOrange;
            SetCaptureUi(false);
            engine.BeginCapture(delegate (int vk)
            {
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        hint.ForeColor = SystemColors.ControlText;
                        SetCaptureUi(true);
                        UpdateHint();
                        if (vk == 0x1B) cancel(); // Esc: cancelled
                        else apply(vk);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        /// <summary>Is vk free to become the key of this layer? Asks about odd choices and about mappings that will go.</summary>
        bool CanUseAsSwitcher(int vk, int layer)
        {
            string name = AppConfig.ToggleName(vk);
            int other = LayerVk(layer == 2 ? 1 : 2);
            if (vk == other)
            {
                MessageBox.Show(this, "«" + name + "» è già il tasto del layer " + (layer == 2 ? 1 : 2) + ".", "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            Profile owner = cfg.SwitcherOwner(vk, null);
            if (owner != null)
            {
                MessageBox.Show(this, "«" + name + "» è già il tasto proprio del profilo «" + owner.Name + "» (impostato nel file ini).",
                    "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            bool typing = (vk >= 0x30 && vk <= 0x5A) || vk == 0x20 || vk == 0x0D || vk == 0x08 || vk == 0x09 ||
                          (vk >= 0xBA && vk <= 0xE2) || (vk >= 0x60 && vk <= 0x6F) || (vk >= 0x21 && vk <= 0x28) || vk == 0x2E;
            bool modifier = vk == 0xA0 || vk == 0xA2 || vk == 0xA4 || vk == 0xA5 || vk == 0x5B || vk == 0x5C || (vk >= 0x10 && vk <= 0x12);
            if (typing || modifier)
            {
                string why = typing ? "si usa per scrivere o per spostarsi nel testo"
                                    : "si usa spesso per le scorciatoie (su tastiera italiana AltGr serve anche per @ # [ ])";
                if (MessageBox.Show(this, "«" + name + "» " + why + ": usarlo per attivare il layer può dare fastidio.\n\nUsarlo comunque?",
                        "KeyLayer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;
            }
            // a layer key is never remapped: say which profiles lose a mapping of it
            var users = cfg.Profiles.Where(p => p.Remap.ContainsKey(vk)).Select(p => "«" + p.Name + "»").ToList();
            if (users.Count > 0)
                return MessageBox.Show(this, "«" + name + "» è rimappato nei profili " + string.Join(", ", users) +
                    ". Un tasto di attivazione non si può rimappare: quelle rimappature verranno rimosse.\n\nContinuare?",
                    "KeyLayer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
            return true;
        }

        void SetLayerKey(int layer, int vk)
        {
            ComboBox cb = layer == 2 ? cbToggle2 : cbToggle;
            if (vk != LayerVk(layer) && vk != 0 && !CanUseAsSwitcher(vk, layer)) { SelectSwitcher(cb, LayerVk(layer)); return; }
            if (layer == 2) cfg.Toggle2Vk = vk;
            else if (vk != 0) { cfg.ToggleVk = vk; kb.State.ToggleVk = vk; }
            cfg.RemoveSwitcherMappings();
            LoadLayerOptions();
            Changed();
            SelectKey(selected);
            UpdateHint();
        }

        /// <summary>Keys, gestures and profiles of the two layers, as in the configuration.</summary>
        void LoadLayerOptions()
        {
            bool was = loading;
            loading = true;
            SelectSwitcher(cbToggle, cfg.ToggleVk);
            SelectSwitcher(cbToggle2, cfg.Toggle2Vk);
            foreach (object o in cbMode.Items) if (((Item)o).Value == (int)cfg.Mode) cbMode.SelectedItem = o;
            foreach (object o in cbMode2.Items) if (((Item)o).Value == (int)cfg.Mode2) cbMode2.SelectedItem = o;
            cbProf1.Items.Clear();
            cbProf2.Items.Clear();
            foreach (Profile p in cfg.Profiles) { cbProf1.Items.Add(p.Name); cbProf2.Items.Add(p.Name); }
            cbProf1.SelectedItem = cfg.Layer1Profile.Name;
            cbProf2.SelectedItem = cfg.Layer2Profile.Name;
            cbMode2.Enabled = cbProf2.Enabled = cfg.Toggle2Vk != 0;
            loading = was;
        }

        /// <summary>The profile of a layer key was changed from the tray menu.</summary>
        public void OnLayerProfilesChanged()
        {
            LoadLayerOptions();
            UpdateHint();
        }

        void LoadOptions()
        {
            loading = true;
            LoadLayerOptions();
            foreach (object o in cbPos.Items) if (((Item)o).Code == cfg.Position) cbPos.SelectedItem = o;
            foreach (object o in cbKbd.Items) if (((Item)o).Code == cfg.KeyboardType) cbKbd.SelectedItem = o;
            if (cbKbd.SelectedItem == null) cbKbd.SelectedIndex = 0;
            if (cbPos.SelectedItem == null) cbPos.SelectedIndex = 0;
            tbOpacity.Value = Math.Max(tbOpacity.Minimum, Math.Min(tbOpacity.Maximum, cfg.Opacity));
            tbScale.Value = Math.Max(tbScale.Minimum, Math.Min(tbScale.Maximum, cfg.Scale));
            lblOpacity.Text = tbOpacity.Value + " %";
            lblScale.Text = tbScale.Value + " %";
            try { chAuto.Checked = Autostart.IsEnabled(); } catch (Exception) { }
            chSticky.Checked = cfg.DisableStickyKeys;
            chBlock.Checked = cfg.BlockUnmapped;
            nudMouse.Value = Math.Max(0, Math.Min(90, cfg.MouseSlowdown));
            loading = false;
        }

        void RefreshList()
        {
            loading = true;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var kv in cfg.Remap.OrderBy(p => KeyNames.Name(p.Key & 0xFFFF), StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Key))
            {
                var li = new ListViewItem(KeyNames.SourceLabel(kv.Key, hkl));
                li.SubItems.Add(kv.Value.Describe(hkl));
                li.Tag = kv.Key;
                li.Selected = kv.Key == CurKey;
                list.Items.Add(li);
            }
            list.EndUpdate();
            loading = false;
        }

        void RefreshProfiles()
        {
            loading = true;
            cbProfile.Items.Clear();
            foreach (Profile p in cfg.Profiles) cbProfile.Items.Add(p.Name);
            cbProfile.SelectedItem = cfg.Active.Name;
            loading = false;
        }

        void SetVariant(int v)
        {
            variant = v;
            loading = true;
            rbPlain.Checked = v == 0;
            rbShift.Checked = v == KeyNames.SrcShift;
            rbCtrl.Checked = v == KeyNames.SrcCtrl;
            loading = false;
            kb.State.Variant = v;
            kb.Invalidate();
        }

        void SelectKey(int vk)
        {
            selected = vk;
            kb.State.SelectedVk = vk;
            kb.Invalidate();
            loading = true;
            foreach (ListViewItem li in list.Items) li.Selected = (int)li.Tag == CurKey;
            loading = false;

            bool has = false;
            Mapping m = null;
            if (vk > 0) has = cfg.Remap.TryGetValue(CurKey, out m);
            bool isToggle = vk > 0 && cfg.IsSwitcher(vk);
            bool editable = vk > 0 && !isToggle;

            if (vk <= 0)
                lblSel.Text = "Nessun tasto selezionato";
            else
            {
                string why = "";
                if (isToggle)
                {
                    int layer = vk == cfg.ToggleVk ? 1 : vk == cfg.Toggle2Vk ? 2 : 0;
                    Profile owner = layer == 1 ? cfg.Layer1Profile : layer == 2 ? cfg.Layer2Profile : cfg.SwitcherOwner(vk, null);
                    why = "\n" + (layer != 0 ? "È il tasto del layer " + layer + " (profilo «" : "Attiva il profilo «") +
                          (owner != null ? owner.Name : "") + (layer != 0 ? "»)" : "»") + ": non si può rimappare.";
                }
                lblSel.Text = "Tasto:  " + KeyNames.SourceLabel(CurKey, hkl) + "   (" + KeyNames.SourceName(CurKey) + ")" + why;
            }

            if (has && m.Steps.Length == 1 && (m.IsSimple || m.Mods == 0)) // a key, or a KeyLayer action alone (in the list too)
            {
                SelectTarget(m.Vk);
                chCtrl.Checked = (m.Mods & Mapping.ModCtrl) != 0;
                chShift.Checked = (m.Mods & Mapping.ModShift) != 0;
                chAlt.Checked = (m.Mods & Mapping.ModAlt) != 0;
                chWin.Checked = (m.Mods & Mapping.ModWin) != 0;
                tbSeq.Text = "";
            }
            else
            {
                if (cbTarget.SelectedIndex < 0) cbTarget.SelectedIndex = 1;
                chCtrl.Checked = chShift.Checked = chAlt.Checked = chWin.Checked = false;
                tbSeq.Text = has ? m.StepsText() : "";
            }
            tbLabel.Text = has && m.Label != null ? m.Label : "";
            cbTarget.Enabled = chCtrl.Enabled = chShift.Enabled = chAlt.Enabled = chWin.Enabled =
                tbSeq.Enabled = tbLabel.Enabled = btAssign.Enabled = editable;
            btAssign.Text = has ? "Aggiorna" : "Assegna";
            btRemove.Enabled = has;
        }

        void Assign()
        {
            if (selected <= 0 || cfg.IsSwitcher(selected)) return;
            string label = tbLabel.Text.Trim().Replace("|", "/");
            Mapping m;
            if (tbSeq.Text.Trim().Length > 0)
            {
                m = Mapping.Parse(tbSeq.Text + (label.Length > 0 ? " | " + label : ""));
                if (m == null)
                {
                    MessageBox.Show(this, "Sequenza non valida. Separa i tasti con la virgola, ad esempio:\n\n" +
                        "End, Enter\nHome, Shift+Down, Ctrl+X\nRight, LayerOff", "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            else
            {
                var it = cbTarget.SelectedItem as Item;
                if (it == null) return;
                int mods = (chCtrl.Checked ? Mapping.ModCtrl : 0) | (chShift.Checked ? Mapping.ModShift : 0) |
                           (chAlt.Checked ? Mapping.ModAlt : 0) | (chWin.Checked ? Mapping.ModWin : 0);
                if (it.Value == selected && mods == 0 && variant == 0 && label.Length == 0)
                {
                    cfg.Remap.Remove(CurKey); // mapped to itself = no remap
                    Changed();
                    SelectKey(selected);
                    return;
                }
                m = new Mapping(new[] { new KeyStroke(it.Value, mods) }, label);
            }
            cfg.Remap[CurKey] = m;
            Changed();
            SelectKey(selected);
        }

        // ---------------------------------------------------------------- profiles

        string AskName(string title, string initial)
        {
            while (true)
            {
                string name = Microsoft.VisualBasic.Interaction.InputBox("Nome del profilo:", title, initial).Trim();
                if (name.Length == 0) return null; // cancelled
                Profile other = cfg.Find(name);
                if (!AppConfig.IsValidProfileName(name))
                    MessageBox.Show(this, "Il nome non può contenere [ ] = ; #", "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (other != null && !string.Equals(other.Name, initial, StringComparison.OrdinalIgnoreCase))
                    MessageBox.Show(this, "Esiste già un profilo «" + other.Name + "».", "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else return name;
                initial = name;
            }
        }

        void LoadTemplate(string name)
        {
            if (cfg.Find(name) != null)
            {
                DialogResult r = MessageBox.Show(this,
                    "Il profilo «" + name + "» esiste già.\n\n" +
                    "Sì: ripristina la versione originale (le tue modifiche a quel profilo andranno perse)\n" +
                    "No: aprilo così com'è",
                    "KeyLayer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.No) { cfg.ActiveProfileName = cfg.Find(name).Name; OnProfileChanged(); changed(); return; }
            }
            cfg.LoadTemplate(name);
            OnProfileChanged();
            changed();
        }

        void NewProfile()
        {
            string name = AskName("Nuovo profilo", "");
            if (name == null) return;
            cfg.Profiles.Add(new Profile(name));
            cfg.ActiveProfileName = name;
            OnProfileChanged();
            changed();
        }

        void RenameProfile()
        {
            Profile p = cfg.Active;
            string name = AskName("Rinomina profilo", p.Name);
            if (name == null || name == p.Name) return;
            cfg.RenameProfile(p, name);
            OnProfileChanged();
            changed();
        }

        void DeleteProfile()
        {
            if (cfg.Profiles.Count <= 1)
            {
                MessageBox.Show(this, "Deve restare almeno un profilo.", "KeyLayer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Profile p = cfg.Active;
            if (MessageBox.Show(this, "Eliminare il profilo «" + p.Name + "» e tutte le sue rimappature?", "KeyLayer",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            cfg.RemoveProfile(p);
            cfg.ActiveProfileName = cfg.Profiles[0].Name;
            OnProfileChanged();
            changed();
        }

        /// <summary>The profile shown here changed, or a profile was added / renamed / deleted: reload everything that shows it.</summary>
        void OnProfileChanged()
        {
            RefreshProfiles();
            LoadLayerOptions();
            kb.State.Map = cfg.Remap;
            kb.State.ProfileName = cfg.Active.Name;
            RefreshList();
            SelectKey(selected);
            kb.Invalidate();
            UpdateHint();
        }

        void StartCapture()
        {
            btCapture.Text = "Premi ora il tasto da rimappare…";
            SetCaptureUi(false);
            engine.BeginCapture(delegate (int vk)
            {
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        btCapture.Text = "Premi un tasto…";
                        SetCaptureUi(true);
                        SelectKey(vk);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        void Changed()
        {
            kb.State.Map = cfg.Remap;
            kb.State.ProfileName = cfg.Active.Name;
            RefreshList();
            kb.Invalidate();
            changed();
        }

        /// <summary>What a short press of a hold-mode layer key does, for the hint.</summary>
        string HoldNote(int vk, ActivationMode mode)
        {
            if (mode != ActivationMode.Hold) return "";
            string key = AppConfig.ToggleName(vk);
            bool modifier = (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C;
            return modifier && !cfg.BlockUnmapped ? " In modalità «tieni premuto», se il primo tasto premuto non è rimappato, " + key +
                                                    " funziona normalmente (es. per le maiuscole)."
                 : modifier ? " In modalità «tieni premuto» " + key + " non scrive le maiuscole: usa l'altro Shift."
                            : " In modalità «tieni premuto», un tocco breve di " + key + " da solo fa la sua funzione normale.";
        }

        void UpdateHint()
        {
            string extra = HoldNote(cfg.ToggleVk, cfg.Mode) + (cfg.HasLayer2 ? HoldNote(cfg.Toggle2Vk, cfg.Mode2) : "");
            string block = cfg.BlockUnmapped
                ? " Con il layer attivo gli altri tasti sono bloccati (diventano rossi nell'overlay); Shift, Ctrl, Alt e Win funzionano."
                : "";
            hint.Text = "Clicca un tasto sulla tastiera (oppure «Premi un tasto…») e scegli in cosa trasformarlo. " +
                        "I tasti rimappati sono in giallo e funzionano solo mentre il layer è attivo: " +
                        string.Join(" · ", cfg.AllGestures()) + "." +
                        block + extra + " Le modifiche vengono salvate subito.";
        }

        /// <summary>The overlay was moved with the MoveOverlay key: show the new position in the list.</summary>
        public void OnPositionChanged()
        {
            bool was = loading;
            loading = true;
            foreach (object o in cbPos.Items) if (((Item)o).Code == cfg.Position) cbPos.SelectedItem = o;
            loading = was;
        }

        public void OnLayerChanged(bool active)
        {
            btTest.Text = active ? "Nascondi overlay" : "Mostra overlay";
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            fitTimer.Dispose();
            engine.CancelCapture();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing); // first the controls that use them
            if (!disposing) return;
            foreach (IDisposable d in owned) d.Dispose();
            owned.Clear();
        }
    }
}
