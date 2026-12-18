using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class SalesView : UserControl
    {
        private readonly SalesService _salesService = new SalesService();
        private List<SaleRecord> _all = new();                 
        private readonly Label lblDay = new() { Name = "lblDayCaption", Text = "Date", AutoSize = true };
        private readonly DateTimePicker dtpDay = new() { Name = "dtpDay" };
        private readonly CheckBox chkFilterDates = new() { Name = "chkFilterDates", Text = "Filter dates", AutoSize = true };
        private readonly Label lblFrom = new() { Name = "lblFromCaption", Text = "From", AutoSize = true };
        private readonly DateTimePicker dtpFrom = new() { Name = "dtpFrom" };
        private readonly Label lblTo = new() { Name = "lblToCaption", Text = "To", AutoSize = true };
        private readonly DateTimePicker dtpTo = new() { Name = "dtpTo" };
        private readonly TextBox txtSearch = new() { Name = "txtSearch", MaxLength = 50 };
        private readonly Button btnClear = new() { Name = "btnClear", Text = "Clear" };
        private readonly Label lblTotal = new() { Name = "lblTotal", AutoSize = false };
        private readonly Label lblCount = new() { Name = "lblCount", AutoSize = true };
        private readonly DataGridView dgvSales = new() { Name = "dgvSales" };

        private Control searchHost = null!;

        public SalesView()
        {
            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;

            Controls.AddRange(new Control[]
            {
                lblDay, dtpDay, chkFilterDates, lblFrom, dtpFrom, lblTo, dtpTo,
                btnClear, lblTotal, dgvSales
            });
            Theme.StyleControls(this);

            const int margin = 24;
            int w = Width;
            foreach (var dtp in new[] { dtpDay, dtpFrom, dtpTo })
            {
                dtp.Format = DateTimePickerFormat.Custom;
                dtp.CustomFormat = "MMM dd, yyyy";
                dtp.Font = Theme.BodyLarge;
                dtp.Value = DateTime.Today;
            }
            foreach (var lbl in new[] { lblDay, lblFrom, lblTo })
                lbl.ForeColor = Theme.OnSurfaceVariant;

            txtSearch.PlaceholderText = "Search item, size, color";
            txtSearch.AccessibleName = "Search sales";
            Theme.Field(this, "", txtSearch, margin, 20, 320);
            searchHost = txtSearch.Parent!;

            LayoutFilters();
            Resize += (s, e) => LayoutFilters();
            UpdateEnabled();

            lblTotal.SetBounds(margin, 74, w - 2 * margin, 36);
            lblTotal.Font = new Font(Theme.TitleMedium.FontFamily, 14f, FontStyle.Bold);
            lblTotal.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblTotal.AutoSize = true;
            lblCount.Font = Theme.BodyMedium;
            lblCount.ForeColor = Theme.OnSurfaceVariant;
            Controls.Add(lblCount);

            dgvSales.SetBounds(margin, 116, w - 2 * margin, Height - 116 - margin);
            dgvSales.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvSales.ReadOnly = true;
            dgvSales.AllowUserToAddRows = false;
            dgvSales.MultiSelect = false;
            dtpDay.ValueChanged += (s, e) => ApplyFilter();
            dtpFrom.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date) dtpTo.Value = dtpFrom.Value;
                ApplyFilter();
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpFrom.Value.Date > dtpTo.Value.Date) dtpFrom.Value = dtpTo.Value;
                ApplyFilter();
            };

            chkFilterDates.CheckedChanged += (s, e) => ApplyFilter();
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            btnClear.Click += (s, e) =>
            {
                dtpDay.Value = dtpFrom.Value = dtpTo.Value = DateTime.Today;
                txtSearch.Clear();
                chkFilterDates.Checked = false;
                ApplyFilter();
            };

            Dock = DockStyle.Fill;
        }

        private void LayoutFilters()
        {
            if (searchHost == null) return;

            const int margin = 24, cy = 40, dtpW = 180;       
            static Size Pref(Control c) => c.GetPreferredSize(Size.Empty);

            int x = margin;
            void Put(Control c, int gap)
            {
                c.Location = new Point(x, cy - Pref(c).Height / 2);
                x += Pref(c).Width + gap;
            }
            void PutDtp(DateTimePicker d, int gap)
            {
                d.SetBounds(x, cy - Pref(d).Height / 2, dtpW, Pref(d).Height);
                x += dtpW + gap;
            }

            Put(lblDay, 8);
            PutDtp(dtpDay, 24);
            Put(chkFilterDates, 16);
            Put(lblFrom, 8);
            PutDtp(dtpFrom, 12);
            Put(lblTo, 8);
            PutDtp(dtpTo, 20);

            int searchW = Math.Clamp(ClientSize.Width - x - btnClear.Width - 12 - margin, 160, 320);
            searchHost.SetBounds(x, 20, searchW, 40);
            btnClear.Location = new Point(x + searchW + 12, 20);
        }

        private void UpdateEnabled()
        {
            bool range = chkFilterDates.Checked;
            dtpDay.Enabled = !range;
            dtpFrom.Enabled = dtpTo.Enabled = range;
        }

        public void Reload()
        {
            _all = _salesService.GetSales(null);
            ApplyFilter();
        }

        private static bool Has(string? value, string word) =>
            value?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;

        private static DateTime? SoldDate(SaleRecord s)
        {
            if (DateTime.TryParse(s.SoldAt, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var d)) return d;
            if (DateTime.TryParse(s.SoldAt, out d)) return d;
            return null;
        }

        private void ApplyFilter()
        {
            UpdateEnabled();

            bool range = chkFilterDates.Checked;
            DateTime from = range ? dtpFrom.Value.Date : dtpDay.Value.Date;
            DateTime to = range ? dtpTo.Value.Date : dtpDay.Value.Date;

            IEnumerable<SaleRecord> query = _all.Where(s =>
            {
                var d = SoldDate(s);
                return d != null && d.Value.Date >= from && d.Value.Date <= to;
            });

            var words = txtSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 0)
                query = query.Where(s => words.All(w => Has(s.Item, w) || Has(s.Size, w) || Has(s.Color, w)));

            var sales = query.ToList();
            dgvSales.DataSource = sales;

            var saleIdCol = dgvSales.Columns["SaleId"];
            if (saleIdCol != null)
                saleIdCol.Visible = false;

            var soldAtCol = dgvSales.Columns["SoldAt"];
            if (soldAtCol != null)
                soldAtCol.HeaderText = "Date / Time";

            var unitPriceCol = dgvSales.Columns["UnitPrice"];
            if (unitPriceCol != null)
                unitPriceCol.DefaultCellStyle.Format = "C2";

            var totalCol = dgvSales.Columns["Total"];
            if (totalCol != null)
                totalCol.DefaultCellStyle.Format = "C2";

            decimal total = sales.Sum(s => s.Total);
            int items = sales.Sum(s => s.Quantity);
            lblTotal.Text = $"Total: {total:C}";
            lblCount.Text = sales.Count == 0
                ? "No sales for this selection."
                : $"{sales.Count} sale(s), {items} item(s) sold";
            lblCount.Location = new Point(lblTotal.Right + 16, lblTotal.Top + 6);
        }
    }
}