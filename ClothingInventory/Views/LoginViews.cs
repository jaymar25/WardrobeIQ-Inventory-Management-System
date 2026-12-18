using System;
using ClothingInventory.Services;
using ClothingInventory.Data;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;
using System.Reflection;

namespace ClothingInventory.Views
{
    public partial class LoginViews : UserControl
    {
        private readonly TextBox txtUsername = new() { Name = "txtUsername", MaxLength = 50 };
        private readonly TextBox txtPassword = new() { Name = "txtPassword", UseSystemPasswordChar = true, MaxLength = 128 };
        private readonly Button btnEye = new() { Name = "btnEye", Text = "Show", TabStop = false };
        private bool reveal;                                  
        private readonly ProductRepository repo = new();
        private readonly Button btnLogin = new() { Name = "btnLogin", Text = "Login" };
        private Panel card = null!;
        private Panel brand = null!;                           
        private PictureBox picLogo = null!;
        private Image? logo;
        private readonly AuthService auth = new();

        public event EventHandler<(string User, string Role)>? LoginSucceeded;

        public LoginViews()
        {
            InitializeComponent();

            Controls.Clear();
            AutoScaleMode = AutoScaleMode.None;
            Dock = DockStyle.Fill;
            Font = Theme.BodyMedium;
            BackColor = Theme.Surface;
            ForeColor = Theme.OnSurface;
            MinimumSize = new Size(820, 480);
            BuildCard();
            Resize += (s, e) => CenterCard();
            CenterCard();
        }

        private void CenterCard()
        {
            if (card == null || brand == null) return;
            int brandW = Math.Max(300, ClientSize.Width * 2 / 5);
            brand.SetBounds(0, 0, brandW, ClientSize.Height);

            int rightW = ClientSize.Width - brandW;
            card.Location = new Point(
                brandW + Math.Max(0, (rightW - card.Width) / 2),
                Math.Max(0, (ClientSize.Height - card.Height) / 2));

            picLogo.Location = new Point(
                (brand.Width - picLogo.Width) / 2,
                (brand.Height - picLogo.Height) / 2);
        }

        private void BuildCard()
        {
            const int pad = 28;
            int w = 360, h = 475;
            int fieldW = w - pad * 2;

            card = new Panel
            {
                Size = new Size(w, h),
                BackColor = Theme.SurfaceContainerLow
            };
            typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(card, true);

            LoadLogo();
            Disposed += (s, e) => logo?.Dispose();
            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Theme.Surface);

                using (var path = Theme.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), 28))
                using (var brush = new SolidBrush(Theme.SurfaceContainerLow))
                    g.FillPath(brush, path);

                if (logo != null)
                {
                    var src = LogoCrop(logo);
                    int lw = 220, lh = lw * src.Height / src.Width;
                    var dest = new Rectangle((card.Width - lw) / 2, 14, lw, lh);
                    using var attrs = new System.Drawing.Imaging.ImageAttributes();
                    attrs.SetColorKey(Color.FromArgb(240, 240, 240), Color.White);
                    g.DrawImage(logo, dest, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
                }

                TextRenderer.DrawText(g, "Sign in to continue", Theme.BodyMedium,
                    new Rectangle(0, 168, card.Width, 22), Theme.OnSurfaceVariant,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            txtUsername.PlaceholderText = "Username";
            txtPassword.PlaceholderText = "Password";
            txtUsername.AccessibleName = "Username";
            txtPassword.AccessibleName = "Password";

            int y = 200;
            y = Theme.Field(card, "", txtUsername, pad, y, fieldW);
            y = Theme.Field(card, "", txtPassword, pad, y, fieldW);

            var pwHost = txtPassword.Parent!;
            txtPassword.Width = pwHost.Width - 12 - 44;               

            btnEye.Size = new Size(32, 32);
            btnEye.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnEye.Location = new Point(pwHost.Width - 32 - 6, (pwHost.Height - 32) / 2);
            pwHost.Controls.Add(btnEye);
            btnEye.BringToFront();
            btnEye.Click += (s, e) =>
            {
                SetReveal(!reveal);
                txtPassword.Focus();
                txtPassword.SelectionStart = txtPassword.TextLength;   
            };

            SetReveal(false);
            btnLogin.Size = new Size(fieldW, 44);
            btnLogin.Location = new Point(pad, y + 20);
            card.Controls.Add(btnLogin);
            Theme.StyleButton(btnLogin, M3Button.Filled, "\uE72E");
            btnLogin.Click += btnLogin_Click;
            KeyEventHandler enterToLogin = (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                btnLogin.PerformClick();
            };
            txtUsername.KeyDown += enterToLogin;
            txtPassword.KeyDown += enterToLogin;

            Controls.Add(card);
        }

        public void FocusUsername() => txtUsername.Focus();

        private void SetReveal(bool on)
        {
            reveal = on;
            txtPassword.UseSystemPasswordChar = !on;
            Theme.StyleButton(btnEye, M3Button.Icon, on ? "\uED1A" : "\uE7B3");
            btnEye.AccessibleName = on ? "Hide password" : "Show password";
        }

        public void ResetForm()
        {
            txtUsername.Clear();
            txtPassword.Clear();
            SetReveal(false);
            Theme.SetError(txtUsername, null);
            Theme.SetError(txtPassword, null);
            txtUsername.Focus();
        }

        private void btnLogin_Click(object? sender, EventArgs e)
        {
            Theme.SetError(txtUsername, null);
            Theme.SetError(txtPassword, null);

            string user = txtUsername.Text.Trim();
            string pass = txtPassword.Text;

            if (user == "")
            {
                Theme.SetError(txtUsername, "Enter your username");
                txtUsername.Focus();
                return;
            }
            if (pass == "")
            {
                Theme.SetError(txtPassword, "Enter your password");
                txtPassword.Focus();
                return;
            }

            UserRecord? account;
            try
            {
                UseWaitCursor = true;
                account = auth.Verify(user, pass);
            }
            catch (Exception ex)
            {
                Theme.Snack(this, "Can't reach the database: " + ex.Message, isError: true);
                return;
            }
            finally
            {
                UseWaitCursor = false;
            }

            if (account != null)
            {
                Session.CurrentUser = account;
                LoginSucceeded?.Invoke(this, (account.Username, account.Role));
            }
            else
            {
                Theme.SetError(txtPassword, "Incorrect username or password");
                Theme.Snack(this, "Login failed. Please try again.", isError: true);
                txtPassword.SelectAll();
                txtPassword.Focus();
            }
        }

        private void LoadLogo()
        {
            var asm = Assembly.GetExecutingAssembly();
            string? name = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("WardrobeLogo.png", StringComparison.OrdinalIgnoreCase));
            if (name == null) return;

            using var stream = asm.GetManifestResourceStream(name);
            if (stream != null) logo = Image.FromStream(stream);
        }

        private static Rectangle LogoCrop(Image img) => new Rectangle(
            (int)(img.Width * 0.05), (int)(img.Height * 0.11),
            (int)(img.Width * 0.89), (int)(img.Height * 0.62));
    }
}