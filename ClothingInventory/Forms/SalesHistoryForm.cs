using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    public partial class SalesHistoryForm : Form
    {
        private readonly SalesService _salesService = new SalesService();

        public SalesHistoryForm()
        {
            InitializeComponent();

            Text = "Sales history";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(960, 580);
            Theme.Apply(this);

            const int margin = 24, top = 88;

            dtpDate.Format = DateTimePickerFormat.Short;
            dtpDate.SetBounds(margin, top + 6, 160, 28);

            lblTotal.AutoSize = false;
            lblTotal.Font = Theme.TitleMedium;
            lblTotal.SetBounds(margin, top + 52, ClientSize.Width - 2 * margin, 28);

            dgvSales.SetBounds(margin, top + 92, ClientSize.Width - 2 * margin,
                ClientSize.Height - (top + 92) - margin);
            dgvSales.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvSales.ReadOnly = true;
            dgvSales.AllowUserToAddRows = false;
            dgvSales.MultiSelect = false;

            dtpDate.Value = DateTime.Today;
            dtpDate.ValueChanged += (s, e) => LoadSales();
            chkAllDates.CheckedChanged += (s, e) => LoadSales();

            Theme.AddAppBar(this, "Sales history", "Review recorded sales");
            Theme.Finish(this);

            LoadSales();
        }

        private void LoadSales()
        {
            dtpDate.Enabled = !chkAllDates.Checked;

            DateTime? day = chkAllDates.Checked ? null : dtpDate.Value.Date;
            var sales = _salesService.GetSales(day);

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
            lblTotal.Text = sales.Count == 0
                ? "No sales for this selection."
                : $"{sales.Count} sale(s), {items} item(s) sold. Total: {total:C}";
        }
    }
}