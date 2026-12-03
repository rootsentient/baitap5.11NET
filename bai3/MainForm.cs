using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace RepairServiceTracker;

public class RepairOrder
{
    public string Id { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string DeviceType { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime ReceivedDate { get; set; } = DateTime.Today;
    public decimal EstimatedCost { get; set; }
    public string Status { get; set; } = "Mới tiếp nhận";
    public string ImagePath { get; set; } = "";
}

public class MainForm : Form
{
    static readonly string[] Statuses = { "Mới tiếp nhận", "Đang sửa", "Chờ linh kiện", "Hoàn tất", "Đã hủy" };
    static readonly string[] Devices = { "Điện thoại", "Laptop", "Máy tính bảng", "Máy in", "Tivi", "Khác" };

    readonly BindingList<RepairOrder> _all = new();
    readonly BindingList<RepairOrder> _view = new();
    readonly BindingSource _bs = new();
    readonly ErrorProvider _ep = new() { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    readonly TextBox txtId = new(), txtName = new(), txtPhone = new(), txtCost = new(), txtSearch = new();
    readonly TextBox txtDesc = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, MinimumSize = new Size(0, 60) };
    readonly ComboBox cboDevice = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox cboStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DateTimePicker dtpDate = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    readonly ComboBox cboFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly PictureBox pic = new() { SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill, MinimumSize = new Size(200, 150) };
    readonly DataGridView grid = new();
    readonly ToolStripStatusLabel lblStatus = new();

    RepairOrder _current;
    bool _suspend;
    string _imagePath = "";

    public MainForm()
    {
        Text = "Repair Service Tracker";
        Size = new Size(1100, 740);
        MinimumSize = new Size(900, 620);
        StartPosition = FormStartPosition.CenterScreen;

        cboDevice.Items.AddRange(Devices);
        cboStatus.Items.AddRange(Statuses);
        cboFilter.Items.Add("Tất cả");
        cboFilter.Items.AddRange(Statuses);
        cboFilter.SelectedIndex = 0;

        BuildLayout();
        SeedData();

        _bs.DataSource = _view;
        grid.DataSource = _bs;

        grid.SelectionChanged += (s, e) => LoadSelected();
        txtSearch.TextChanged += (s, e) => ApplyFilter();
        cboFilter.SelectedIndexChanged += (s, e) => ApplyFilter();
        FormClosed += (s, e) => pic.Image?.Dispose();

        ApplyFilter();
        ClearForm();
    }

    // ---------- UI ----------
    void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Khu vực trên: bên trái nhập liệu, bên phải ảnh thiết bị
        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));

        var input = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4 };
        input.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddField(input, "Mã đơn:", txtId, 0, 0);
        AddField(input, "Tên khách hàng:", txtName, 2, 0);
        AddField(input, "Số điện thoại:", txtPhone, 0, 1);
        AddField(input, "Loại thiết bị:", cboDevice, 2, 1);
        AddField(input, "Ngày tiếp nhận:", dtpDate, 0, 2);
        AddField(input, "Chi phí dự kiến:", txtCost, 2, 2);
        AddField(input, "Trạng thái:", cboStatus, 0, 3);
        AddField(input, "Mô tả lỗi:", txtDesc, 0, 4, 3);

        var picPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8, 0, 0, 0) };
        picPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        picPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        picPanel.Controls.Add(pic, 0, 0);
        picPanel.Controls.Add(Btn("Chọn ảnh...", (s, e) => ChooseImage()), 0, 1);

        top.Controls.Add(input, 0, 0);
        top.Controls.Add(picPanel, 1, 0);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[]
        {
            Btn("Thêm", (s, e) => AddItem()),
            Btn("Cập nhật", (s, e) => UpdateItem()),
            Btn("Xóa", (s, e) => DeleteItem()),
            Btn("Làm mới", (s, e) => ClearForm()),
        });

        txtSearch.Width = 220;
        var filter = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        filter.Controls.AddRange(new Control[]
        {
            Lbl("Tìm (mã đơn/tên/SĐT):"), txtSearch,
            Lbl("Trạng thái:"), cboFilter,
            Btn("Xóa lọc", (s, e) => { txtSearch.Clear(); cboFilter.SelectedIndex = 0; }),
        });

        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SystemColors.Window;
        grid.Columns.Add(Col("Mã đơn", "Id", 60));
        grid.Columns.Add(Col("Khách hàng", "CustomerName", 110));
        grid.Columns.Add(Col("SĐT", "Phone", 85));
        grid.Columns.Add(Col("Thiết bị", "DeviceType", 85));
        grid.Columns.Add(Col("Mô tả lỗi", "Description", 150));
        grid.Columns.Add(Col("Ngày nhận", "ReceivedDate", 80, "dd/MM/yyyy"));
        var cCost = Col("Chi phí (đ)", "EstimatedCost", 90, "N0");
        cCost.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        grid.Columns.Add(cCost);
        grid.Columns.Add(Col("Trạng thái", "Status", 90));

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(btns, 0, 1);
        root.Controls.Add(filter, 0, 2);
        root.Controls.Add(grid, 0, 3);

        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("Tệp");
        file.DropDownItems.Add(new ToolStripMenuItem("Xuất CSV...", null, (s, e) => ExportCsv()));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem("Thoát", null, (s, e) => Close()));
        menu.Items.Add(file);

        var status = new StatusStrip();
        status.Items.Add(lblStatus);

        Controls.Add(root);
        Controls.Add(status);
        Controls.Add(menu);
        MainMenuStrip = menu;
    }

    static void AddField(TableLayoutPanel t, string label, Control c, int col, int row, int span = 1)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, col, row);
        c.Dock = DockStyle.Fill;
        t.Controls.Add(c, col + 1, row);
        if (span > 1) t.SetColumnSpan(c, span);
    }

    static Label Lbl(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(8, 7, 3, 0) };

    static Button Btn(string text, EventHandler h)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 30) };
        b.Click += h;
        return b;
    }

    static DataGridViewTextBoxColumn Col(string header, string prop, float weight, string fmt = null)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, FillWeight = weight };
        if (fmt != null) c.DefaultCellStyle.Format = fmt;
        return c;
    }

    // ---------- Data ----------
    void SeedData()
    {
        var t = DateTime.Today;
        _all.Add(new RepairOrder { Id = "SC001", CustomerName = "Nguyễn Văn An", Phone = "0912345678", DeviceType = "Điện thoại", Description = "Vỡ màn hình, cần thay mới", ReceivedDate = t.AddDays(-3), EstimatedCost = 1500000, Status = "Đang sửa" });
        _all.Add(new RepairOrder { Id = "SC002", CustomerName = "Trần Thị Bích", Phone = "0987654321", DeviceType = "Laptop", Description = "Không lên nguồn", ReceivedDate = t.AddDays(-2), EstimatedCost = 800000, Status = "Chờ linh kiện" });
        _all.Add(new RepairOrder { Id = "SC003", CustomerName = "Lê Minh Cường", Phone = "0903123456", DeviceType = "Máy in", Description = "Kẹt giấy liên tục", ReceivedDate = t.AddDays(-7), EstimatedCost = 300000, Status = "Hoàn tất" });
        _all.Add(new RepairOrder { Id = "SC004", CustomerName = "Phạm Thu Dung", Phone = "0368112233", DeviceType = "Tivi", Description = "Có hình không có tiếng", ReceivedDate = t, EstimatedCost = 450000, Status = "Mới tiếp nhận" });
    }

    void ApplyFilter()
    {
        string kw = txtSearch.Text.Trim();
        IEnumerable<RepairOrder> q = _all;
        if (kw.Length > 0)
            q = q.Where(o => o.Id.Contains(kw, StringComparison.CurrentCultureIgnoreCase)
                          || o.CustomerName.Contains(kw, StringComparison.CurrentCultureIgnoreCase)
                          || o.Phone.Contains(kw));
        if (cboFilter.SelectedIndex > 0)
            q = q.Where(o => o.Status == (string)cboFilter.SelectedItem);
        var list = q.OrderBy(o => o.Id).ToList();

        _suspend = true;
        _view.RaiseListChangedEvents = false;
        _view.Clear();
        foreach (var o in list) _view.Add(o);
        _view.RaiseListChangedEvents = true;
        _view.ResetBindings();

        int i = _current == null ? -1 : _view.IndexOf(_current);
        grid.ClearSelection();
        if (i >= 0)
        {
            grid.CurrentCell = grid.Rows[i].Cells[0];
            grid.Rows[i].Selected = true;
        }
        else _current = null;
        _suspend = false;

        // Đơn chưa hoàn tất = không phải "Hoàn tất" và không phải "Đã hủy"
        decimal pending = _view.Where(o => o.Status != "Hoàn tất" && o.Status != "Đã hủy").Sum(o => o.EstimatedCost);
        lblStatus.Text = $"Số đơn: {_view.Count} (tổng {_all.Count})  |  Tổng chi phí dự kiến đơn chưa hoàn tất: {pending:N0} đ";
    }

    void LoadSelected()
    {
        if (_suspend || grid.SelectedRows.Count == 0) return;
        if (grid.SelectedRows[0].DataBoundItem is not RepairOrder o) return;
        _current = o;
        _ep.Clear();
        txtId.Text = o.Id;
        txtName.Text = o.CustomerName;
        txtPhone.Text = o.Phone;
        cboDevice.SelectedItem = o.DeviceType;
        txtDesc.Text = o.Description;
        dtpDate.Value = o.ReceivedDate;
        txtCost.Text = o.EstimatedCost.ToString("0.##", CultureInfo.CurrentCulture);
        cboStatus.SelectedItem = o.Status;
        ShowImage(o.ImagePath);
    }

    void ClearForm()
    {
        _current = null;
        _ep.Clear();
        txtId.Clear(); txtName.Clear(); txtPhone.Clear(); txtDesc.Clear();
        txtCost.Text = "0";
        dtpDate.Value = DateTime.Today;
        cboDevice.SelectedIndex = 0;
        cboStatus.SelectedIndex = 0;
        ShowImage("");
        grid.ClearSelection();
        txtId.Focus();
    }

    // ---------- Image ----------
    void ChooseImage()
    {
        using var dlg = new OpenFileDialog { Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif" };
        if (dlg.ShowDialog() == DialogResult.OK) ShowImage(dlg.FileName);
    }

    void ShowImage(string path)
    {
        var old = pic.Image;
        pic.Image = null;
        old?.Dispose();
        _imagePath = path ?? "";
        if (_imagePath == "" || !File.Exists(_imagePath)) return;
        try
        {
            // Copy vào Bitmap để không khóa file ảnh gốc
            using var src = Image.FromFile(_imagePath);
            pic.Image = new Bitmap(src);
        }
        catch (Exception ex) when (ex is OutOfMemoryException or IOException)
        {
            MessageBox.Show("Không đọc được ảnh đã chọn.");
        }
    }

    // ---------- Validation ----------
    bool TryCost(out decimal cost) =>
        decimal.TryParse(txtCost.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out cost);

    bool ValidateForm(RepairOrder current)
    {
        _ep.Clear();
        bool ok = true;
        void Err(Control c, string msg) { _ep.SetError(c, msg); ok = false; }

        string id = txtId.Text.Trim();
        if (id == "") Err(txtId, "Bắt buộc nhập mã đơn");
        else if (_all.Any(o => o.Id.Equals(id, StringComparison.OrdinalIgnoreCase) && !ReferenceEquals(o, current)))
            Err(txtId, "Mã đơn đã tồn tại");

        if (txtName.Text.Trim() == "") Err(txtName, "Tên khách hàng không được để trống");
        if (txtPhone.Text.Trim() == "") Err(txtPhone, "Số điện thoại không được để trống");

        if (!TryCost(out decimal cost)) Err(txtCost, "Chi phí dự kiến phải là số");
        else if (cost < 0) Err(txtCost, "Chi phí dự kiến không được âm");

        if (txtDesc.Text.Trim() == "") Err(txtDesc, "Bắt buộc nhập mô tả lỗi");
        return ok;
    }

    void Fill(RepairOrder o)
    {
        TryCost(out decimal cost);
        o.Id = txtId.Text.Trim();
        o.CustomerName = txtName.Text.Trim();
        o.Phone = txtPhone.Text.Trim();
        o.DeviceType = (string)cboDevice.SelectedItem;
        o.Description = txtDesc.Text.Trim();
        o.ReceivedDate = dtpDate.Value.Date;
        o.EstimatedCost = cost;
        o.Status = (string)cboStatus.SelectedItem;
        o.ImagePath = _imagePath;
    }

    // ---------- Actions ----------
    static bool Confirm(string msg) =>
        MessageBox.Show(msg, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    void AddItem()
    {
        if (!ValidateForm(null)) return;
        if (!Confirm("Thêm đơn sửa chữa mới?")) return;
        var o = new RepairOrder();
        Fill(o);
        _all.Add(o);
        _current = o;
        ApplyFilter();
    }

    void UpdateItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một đơn trong danh sách."); return; }
        if (!ValidateForm(_current)) return;
        if (!Confirm("Cập nhật đơn này?")) return;
        Fill(_current);
        ApplyFilter();
    }

    void DeleteItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một đơn trong danh sách."); return; }
        if (!Confirm($"Xóa đơn {_current.Id}?")) return;
        _all.Remove(_current);
        _current = null;
        ApplyFilter();
        ClearForm();
    }

    // ---------- CSV ----------
    static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    void ExportCsv()
    {
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"don_sua_chua_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("Mã đơn,Tên khách hàng,Số điện thoại,Loại thiết bị,Mô tả lỗi,Ngày tiếp nhận,Chi phí dự kiến,Trạng thái");
        foreach (var o in _view)
            sb.AppendLine(string.Join(",", new[]
            {
                o.Id, o.CustomerName, o.Phone, o.DeviceType, o.Description,
                o.ReceivedDate.ToString("dd/MM/yyyy"), o.EstimatedCost.ToString("0.##", CultureInfo.InvariantCulture), o.Status
            }.Select(Q)));
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất {_view.Count} đơn.");
        }
        catch (IOException ex) { MessageBox.Show("Không ghi được file: " + ex.Message); }
    }
}
