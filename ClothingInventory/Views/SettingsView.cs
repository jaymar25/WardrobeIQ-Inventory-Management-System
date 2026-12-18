using System.Drawing.Drawing2D;
using ClothingInventory.Data;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    
    public class SettingsPage : UserControl
    {
        private new const int Left = 32;

        private const int CardWidth = 560;
        private const int FieldWidth = 360;

        private readonly AuthService _auth = new();
        private bool _addStaffBuilt;

        private readonly Panel _overview = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        private readonly Panel _addStaff = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };

        private readonly TextBox _txtUsername = new() { MaxLength = 50 };
        private readonly TextBox _txtPassword = new() { MaxLength = 128, UseSystemPasswordChar = true };
        private readonly TextBox _txtConfirm = new() { MaxLength = 128, UseSystemPasswordChar = true };
        private Button? _eyePassword, _eyeConfirm;
        private readonly Button _btnCreate = new() { Name = "btnCreateStaff", Text = "Create" };
        private readonly Button _btnCancel = new() { Name = "btnCancelStaff", Text = "Cancel" };

        public SettingsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Surface;
            ForeColor = Theme.OnSurface;
            Font = Theme.BodyMedium;

            Controls.Add(_addStaff);
            Controls.Add(_overview);
            Reload();
        }

        public void Reload()
        {
            ClearForm();

            foreach (Control c in _overview.Controls.Cast<Control>().ToList())
            {
                _overview.Controls.Remove(c);
                c.Dispose();
            }

            var user = Session.CurrentUser;
            if (user?.Role == Roles.Staff)
            {
                BuildOverview(user);
            }
            else
            {
                _overview.Controls.Add(Heading("Settings", new Point(Left, 24)));
                _overview.Controls.Add(new Label
                {
                    Text = "Sign in with a staff account to see settings.",
                    Font = Theme.BodyMedium,
                    ForeColor = Theme.OnSurfaceVariant,
                    AutoSize = true,
                    Location = new Point(Left, 72)
                });
            }

            ShowOverview();
        }


        private void BuildOverview(UserRecord user)
        {
            _overview.Controls.Add(Heading("Settings", new Point(Left, 24)));

            var owner = new SettingsCard("Account owner") { Bounds = new Rectangle(Left, 72, CardWidth, 132) };
            owner.Controls.Add(new Avatar(user.Username) { Location = new Point(20, 52) });
            owner.Controls.Add(new Label
            {
                Text = user.Username,
                Font = Theme.TitleMedium,
                ForeColor = Theme.OnSurface,
                BackColor = Theme.SurfaceContainerLow,
                AutoSize = true,
                Location = new Point(90, 56)
            });
            owner.Controls.Add(new Label
            {
                Text = user.LastLoginUtc is DateTime t
                    ? "Last login  " + t.ToLocalTime().ToString("MMM d, yyyy  h:mm tt")
                    : "First login",
                Font = Theme.BodyMedium,
                ForeColor = Theme.OnSurfaceVariant,
                BackColor = Theme.SurfaceContainerLow,
                AutoSize = true,
                Location = new Point(90, 82)
            });
            _overview.Controls.Add(owner);

            var staff = new SettingsCard("Staff accounts") { Bounds = new Rectangle(Left, owner.Bottom + 16, CardWidth, 150) };
            staff.Controls.Add(new Label
            {
                Text = "Give each staff member their own username and password for signing in.",
                Font = Theme.BodyMedium,
                ForeColor = Theme.OnSurfaceVariant,
                BackColor = Theme.SurfaceContainerLow,
                AutoSize = false,
                Bounds = new Rectangle(20, 44, CardWidth - 40, 40)
            });

            var btnAdd = new Button { Name = "btnAddStaff", Text = "Add staff account", Location = new Point(20, 88) };
            staff.Controls.Add(btnAdd);
            Theme.StyleButton(btnAdd, M3Button.Filled, "\uE8FA");
            btnAdd.Click += (_, _) => ShowAddStaff();
            _overview.Controls.Add(staff);
        }

        private void BuildAddStaff()
        {
            var back = new Button
            {
                Name = "btnBackSettings",
                Text = "Back",
                AccessibleName = "Back to settings",
                Size = new Size(40, 40),
                Location = new Point(20, 20)
            };
            _addStaff.Controls.Add(back);
            Theme.StyleButton(back, M3Button.Icon, "\uE72B");
            back.Click += (_, _) => Cancel();

            _addStaff.Controls.Add(Heading("Add staff account", new Point(68, 24)));
            _addStaff.Controls.Add(new Label
            {
                Text = "Passwords need at least 8 characters and can't contain the username.",
                Font = Theme.BodyMedium,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = true,
                MaximumSize = new Size(CardWidth, 0),
                Location = new Point(Left, 72)
            });

            int y = 104;
            y = Theme.Field(_addStaff, "New username", _txtUsername, Left, y, FieldWidth);
            y = Theme.Field(_addStaff, "New password", _txtPassword, Left, y, FieldWidth);
            y = Theme.Field(_addStaff, "Confirm password", _txtConfirm, Left, y, FieldWidth);

            _eyePassword = AddEye(_txtPassword);
            _eyeConfirm = AddEye(_txtConfirm);
            y += 8;

            _btnCreate.Location = new Point(Left, y);
            _addStaff.Controls.Add(_btnCreate);
            Theme.StyleButton(_btnCreate, M3Button.Filled, "\uE73E");

            _addStaff.Controls.Add(_btnCancel);
            Theme.StyleButton(_btnCancel, M3Button.Outlined, "\uE711");
            _btnCancel.Location = new Point(_btnCreate.Right + 8, y);

            _btnCreate.Click += async (_, _) => await CreateAsync();
            _btnCancel.Click += (_, _) => Cancel();

            foreach (var box in new[] { _txtUsername, _txtPassword, _txtConfirm })
            {
                box.KeyDown += (_, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _btnCreate.PerformClick(); }
                    else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Cancel(); }
                };
            }
        }

        private async Task CreateAsync()
        {
            ClearErrors();

            if (Session.CurrentUser?.Role != Roles.Staff)
            {
                Theme.Snack(this, "Only staff can create staff accounts.", isError: true);
                return;
            }

            string username = _txtUsername.Text;
            string password = _txtPassword.Text;

            string? problem = AuthService.CheckUsername(username);
            if (problem != null) { ShowError(_txtUsername, problem); return; }

            problem = AuthService.CheckPassword(password, username);
            if (problem != null) { ShowError(_txtPassword, problem); return; }

            if (password != _txtConfirm.Text) { ShowError(_txtConfirm, "Passwords don't match"); return; }

            SetBusy(true);
            try
            {
                var (ok, message) = await Task.Run(() => _auth.CreateUser(username, password, Roles.Staff));
                if (!ok)
                {
                    ShowError(_txtUsername, message);
                    return;
                }

                ClearForm();
                ShowOverview();
                Theme.Snack(this, $"Staff account \"{AuthService.Normalize(username)}\" created.");
            }
            catch (Exception ex)
            {
                Theme.Snack(this, "Couldn't save the account: " + ex.Message, isError: true);
            }
            finally
            {
                if (!IsDisposed) SetBusy(false);
            }
        }

        private void ShowOverview()
        {
            _addStaff.Visible = false;
            _overview.Visible = true;
        }

        private void ShowAddStaff()
        {
            if (!_addStaffBuilt)
            {
                BuildAddStaff();
                _addStaffBuilt = true;
            }

            ClearForm();
            _overview.Visible = false;
            _addStaff.Visible = true;
            _txtUsername.Focus();
        }

        private void Cancel()
        {
            ClearForm();
            ShowOverview();
        }

        private void ClearForm()
        {
            _txtUsername.Clear();
            _txtPassword.Clear();
            _txtConfirm.Clear();
            if (_eyePassword != null) SetReveal(_txtPassword, _eyePassword, false);
            if (_eyeConfirm != null) SetReveal(_txtConfirm, _eyeConfirm, false);
            ClearErrors();
        }

        private void ClearErrors()
        {
            Theme.SetError(_txtUsername, null);
            Theme.SetError(_txtPassword, null);
            Theme.SetError(_txtConfirm, null);
        }

        private static void ShowError(TextBox box, string message)
        {
            Theme.SetError(box, message);
            box.Focus();
            box.SelectAll();
        }

        private void SetBusy(bool busy)
        {
            UseWaitCursor = busy;
            _btnCreate.Enabled = _btnCancel.Enabled = !busy;
            _txtUsername.Enabled = _txtPassword.Enabled = _txtConfirm.Enabled = !busy;
        }

        private static Button AddEye(TextBox box)
        {
            var host = box.Parent!;
            box.Width = host.Width - 12 - 44;

            var eye = new Button
            {
                Text = "Show",
                TabStop = false,
                Size = new Size(32, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(host.Width - 32 - 6, (host.Height - 32) / 2)
            };
            host.Controls.Add(eye);
            eye.BringToFront();

            eye.Click += (_, _) =>
            {
                SetReveal(box, eye, box.UseSystemPasswordChar);
                box.Focus();
                box.SelectionStart = box.TextLength;
            };

            SetReveal(box, eye, false);
            return eye;
        }

        private static void SetReveal(TextBox box, Button eye, bool on)
        {
            box.UseSystemPasswordChar = !on;
            Theme.StyleButton(eye, M3Button.Icon, on ? "\uED1A" : "\uE7B3");
            eye.AccessibleName = on ? "Hide password" : "Show password";
        }

        private static Label Heading(string text, Point at) => new()
        {
            Text = text,
            Font = Theme.TitleLarge,
            ForeColor = Theme.OnSurface,
            AutoSize = true,
            Location = at
        };

        private sealed class SettingsCard : Panel
        {
            private readonly string _title;

            public SettingsCard(string title)
            {
                _title = title;
                BackColor = Theme.SurfaceContainerLow;
                DoubleBuffered = true;
                ResizeRedraw = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent?.BackColor ?? Theme.Surface);

                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = Theme.RoundedRect(r, 12))
                using (var brush = new SolidBrush(BackColor))
                    g.FillPath(brush, path);

                TextRenderer.DrawText(g, _title, Theme.LabelMedium, new Point(20, 16),
                    Theme.OnSurfaceVariant, TextFormatFlags.NoPadding);
            }
        }

        private sealed class Avatar : Control
        {
            private readonly string _letter;
            private readonly Font _letterFont = new("Segoe UI Semibold", 18F);

            public Avatar(string name)
            {
                _letter = string.IsNullOrWhiteSpace(name) ? "?" : char.ToUpperInvariant(name.Trim()[0]).ToString();
                Size = new Size(56, 56);
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent?.BackColor ?? Theme.SurfaceContainerLow);

                using (var brush = new SolidBrush(Theme.PrimaryContainer))
                    g.FillEllipse(brush, 0, 0, Width - 1, Height - 1);

                TextRenderer.DrawText(g, _letter, _letterFont, ClientRectangle, Theme.OnPrimaryContainer,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _letterFont.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
