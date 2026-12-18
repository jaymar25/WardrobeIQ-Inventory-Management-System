using ClothingInventory.Services;
using ClothingInventory.Views;

namespace ClothingInventory.Forms
{
    public partial class StaffForm : Form
    {
        private readonly Panel _content = new() { Dock = DockStyle.Fill };
        private readonly NavRail _rail = new();
        private readonly SearchView _search = new();
        private readonly InventoryView _inventory = new();
        private readonly SalesView _sales = new();
        private readonly SettingsPage _settings = new();
        public bool LoggedOut { get; private set; }

        public StaffForm()
        {
            InitializeComponent();

            Text = "Staff";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1400, 800);
            Theme.Apply(this);

            _content.BackColor = Theme.Surface;
            _content.Controls.Add(_search);
            _content.Controls.Add(_inventory);
            _content.Controls.Add(_sales);
            _content.Controls.Add(_settings);

            _rail.AddItem("\uE721", "Search");
            _rail.AddItem("\uE8F1", "Inventory");
            _rail.AddItem("\uE81C", "Sales");
            _rail.AddItem("\uE713", "Settings");
            _rail.CanLeave = target => _rail.SelectedIndex != 1 || target == 1 || _inventory.ConfirmLeave();
            _rail.SelectedIndexChanged += (s, e) => ShowView(_rail.SelectedIndex);

            Controls.Add(_content);
            Controls.Add(_rail);
            Theme.AddAppBar(this, Greeting(),"Search stock, manage items and review sales", back: false);
            _content.BringToFront();
            var btnLogout = new Button { Name = "btnLogout", Text = "Log out", Size = new Size(120, 40) };
            Controls.Add(btnLogout);
            Theme.StyleButton(btnLogout, M3Button.Outlined, "\uE7E8");
            btnLogout.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLogout.Location = new Point(ClientSize.Width - btnLogout.Width - 24, 16);
            btnLogout.BringToFront();
            btnLogout.Click += (s, e) =>
            {
                if (!Theme.Confirm(this, "Log out", "Are you sure you want to log out?", "Log out")) return;
                LoggedOut = true;
                Close();
            };

            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) return;
                if (!_inventory.ConfirmLeave())
                {
                    e.Cancel = true;
                    LoggedOut = false;
                }
            };

            Theme.Finish(this, escapeCloses: false);
            Shown += (s, e) => _search.FocusSearch();

            _rail.SelectedIndex = 0;
        }

        private void ShowView(int index)
        {
            _search.Visible = index == 0;
            _inventory.Visible = index == 1;
            _sales.Visible = index == 2;
            _settings.Visible = index == 3;

            switch (index)
            {
                case 0: _search.Reload(); break;
                case 1: _inventory.Reload(); break;
                case 2: _sales.Reload(); break;
                case 3: _settings.Reload(); break;
            }
        }

        private static string Greeting()
        {
            string name = Session.CurrentUser?.Username ?? "";
            if (name == "") name = "Staff";
            name = char.ToUpper(name[0]) + name[1..];

            string[] greetings = { "Hello", "Welcome back"};
            return $"{greetings[Random.Shared.Next(greetings.Length)]}, {name}!";
        }
    }

}