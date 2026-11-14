using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PinTop
{
    internal sealed class AppRulesForm : Form
    {
        private readonly AppSettings _settings;
        private readonly Action _onRulesChanged;

        private ListBox _lstExcluded;
        private ListBox _lstAutoPin;
        private ListBox _lstOffsets;

        public AppRulesForm(AppSettings settings, Action onRulesChanged, Icon windowIcon)
        {
            _settings = settings;
            _onRulesChanged = onRulesChanged;

            Text = Strings.RulesTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(440, 390);
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.FromArgb(245, 247, 250);
            if (windowIcon != null) Icon = windowIcon;

            InitializeControls();
            ReloadLists();
        }

        private void InitializeControls()
        {
            Label lblHint = new Label();
            lblHint.Text = Strings.RulesHint;
            lblHint.Location = new Point(14, 12);
            lblHint.Size = new Size(412, 32);
            lblHint.ForeColor = Color.FromArgb(80, 90, 105);

            Label lblExcl = new Label();
            lblExcl.Text = Strings.RulesExcluded;
            lblExcl.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblExcl.Location = new Point(14, 48);
            lblExcl.AutoSize = true;

            _lstExcluded = new ListBox();
            _lstExcluded.Location = new Point(14, 68);
            _lstExcluded.Size = new Size(300, 68);

            Button btnRemExcl = new Button();
            btnRemExcl.Text = Strings.BtnRemove;
            btnRemExcl.Location = new Point(324, 68);
            btnRemExcl.Size = new Size(102, 30);
            btnRemExcl.Click += delegate
            {
                string exe = _lstExcluded.SelectedItem as string;
                if (!string.IsNullOrEmpty(exe))
                {
                    _settings.SetExcluded(exe, false);
                    ReloadLists();
                    if (_onRulesChanged != null) _onRulesChanged();
                }
            };

            Label lblAuto = new Label();
            lblAuto.Text = Strings.RulesAutoPin;
            lblAuto.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblAuto.Location = new Point(14, 146);
            lblAuto.AutoSize = true;

            _lstAutoPin = new ListBox();
            _lstAutoPin.Location = new Point(14, 166);
            _lstAutoPin.Size = new Size(300, 68);

            Button btnRemAuto = new Button();
            btnRemAuto.Text = Strings.BtnRemove;
            btnRemAuto.Location = new Point(324, 166);
            btnRemAuto.Size = new Size(102, 30);
            btnRemAuto.Click += delegate
            {
                string exe = _lstAutoPin.SelectedItem as string;
                if (!string.IsNullOrEmpty(exe))
                {
                    _settings.SetAutoPin(exe, false);
                    ReloadLists();
                    if (_onRulesChanged != null) _onRulesChanged();
                }
            };

            Label lblOff = new Label();
            lblOff.Text = Strings.RulesOffsets;
            lblOff.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblOff.Location = new Point(14, 244);
            lblOff.AutoSize = true;

            _lstOffsets = new ListBox();
            _lstOffsets.Location = new Point(14, 264);
            _lstOffsets.Size = new Size(300, 68);

            Button btnResetOff = new Button();
            btnResetOff.Text = Strings.BtnReset;
            btnResetOff.Location = new Point(324, 264);
            btnResetOff.Size = new Size(102, 30);
            btnResetOff.Click += delegate
            {
                OffsetItem item = _lstOffsets.SelectedItem as OffsetItem;
                if (item != null)
                {
                    _settings.ResetOffset(item.ExeName);
                    ReloadLists();
                    if (_onRulesChanged != null) _onRulesChanged();
                }
            };

            Button btnClose = new Button();
            btnClose.Text = Strings.BtnClose;
            btnClose.Location = new Point(324, 344);
            btnClose.Size = new Size(102, 32);
            btnClose.Click += delegate { Close(); };

            Controls.Add(lblHint);
            Controls.Add(lblExcl);
            Controls.Add(_lstExcluded);
            Controls.Add(btnRemExcl);
            Controls.Add(lblAuto);
            Controls.Add(_lstAutoPin);
            Controls.Add(btnRemAuto);
            Controls.Add(lblOff);
            Controls.Add(_lstOffsets);
            Controls.Add(btnResetOff);
            Controls.Add(btnClose);
        }

        private void ReloadLists()
        {
            _lstExcluded.Items.Clear();
            foreach (string exe in _settings.ExcludedApps)
            {
                _lstExcluded.Items.Add(exe);
            }

            _lstAutoPin.Items.Clear();
            foreach (string exe in _settings.AutoPinApps)
            {
                _lstAutoPin.Items.Add(exe);
            }

            _lstOffsets.Items.Clear();
            foreach (KeyValuePair<string, int> kv in _settings.AppOffsets)
            {
                _lstOffsets.Items.Add(new OffsetItem(kv.Key, kv.Value));
            }
        }

        private sealed class OffsetItem
        {
            public readonly string ExeName;
            public readonly int Offset;

            public OffsetItem(string exeName, int offset)
            {
                ExeName = exeName;
                Offset = offset;
            }

            public override string ToString()
            {
                return string.Format("{0}: {1} px", ExeName, Offset);
            }
        }
    }
}
