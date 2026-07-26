using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Reports.Reports;
using CsCareJsonDemo.WinForms.Editors;
using CsCareJsonDemo.WinForms.Services;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Newtonsoft.Json.Linq;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UserDesigner;


namespace CsCareJsonDemo.WinForms.Forms
{
    // Form duy nhất của demo (DEMO SIMPLE v3): nạp danh mục JSONC, mở/tạo phiếu,
    // nhập ma trận động, lưu file JSON output, load lại và in report động.
    public partial class frmDemoPhieuChamSoc : XtraForm
    {
        private readonly JsoncFileService _jsonc;
        private DemoDataContext _ctx;
        private DemoEditorFactory _editorFactory;
        private DynamicGridBuilder _gridBuilder;
        private GridPayloadMapper _mapper;
        private PhieuFileService _phieuFile;

        private CsPhieuChamSocModel _phieu;
        private string _currentPath;      // đường dẫn file phiếu đang mở
        private string _baseFolder;       // gốc DemoData

        public frmDemoPhieuChamSoc()
        {
            InitializeComponent();
            _jsonc = new JsoncFileService();
            _baseFolder = ResolveDemoDataFolder();
            SetColumnButtonsEnabled(false);
            btnLuu.Enabled = false;
            btnLoadLai.Enabled = false;
            btnInReport.Enabled = false;

            // Tự nạp danh mục nếu tìm thấy thư mục DemoData/Tables.
            if (_baseFolder != null && Directory.Exists(Path.Combine(_baseFolder, "Tables")))
            {
                TryLoadTables(Path.Combine(_baseFolder, "Tables"));
            }
        }

        // ==================== NẠP DANH MỤC ====================

        private void btnMoDanhMuc_Click(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialogWrapper())
            {
                var start = _baseFolder != null ? Path.Combine(_baseFolder, "Tables") : null;
                var folder = dlg.Show("Chọn thư mục DemoData/Tables", start);
                if (string.IsNullOrEmpty(folder))
                {
                    return;
                }
                TryLoadTables(folder);
            }
        }

        private void TryLoadTables(string tablesFolder)
        {
            try
            {
                _ctx = new DemoDataContext(_jsonc);
                _ctx.LoadAll(tablesFolder);
                _editorFactory = new DemoEditorFactory();
                _gridBuilder = new DynamicGridBuilder(_ctx, _editorFactory);
                _mapper = new GridPayloadMapper(_ctx);

                var outputFolder = _baseFolder != null
                    ? Path.Combine(_baseFolder, "Output")
                    : Path.Combine(Path.GetDirectoryName(tablesFolder) ?? ".", "Output");
                _phieuFile = new PhieuFileService(_jsonc, outputFolder);

                SetStatus("Đã nạp danh mục: " + tablesFolder +
                    " (chỉ tiêu: " + _ctx.ChiTieu.Count + ", giá trị: " + _ctx.GiaTri.Count + ")");
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Lỗi nạp danh mục:\n" + ex.Message);
            }
        }

        // ==================== MỞ / TẠO PHIẾU ====================

        private void btnMoPhieu_Click(object sender, EventArgs e)
        {
            if (!EnsureCatalog())
            {
                return;
            }
            using (var ofd = new System.Windows.Forms.OpenFileDialog())
            {
                ofd.Filter = "Phiếu JSON/JSONC (*.jsonc;*.json)|*.jsonc;*.json|Tất cả (*.*)|*.*";
                if (_baseFolder != null)
                {
                    var phieuDir = Path.Combine(_baseFolder, "Phieu");
                    if (Directory.Exists(phieuDir))
                    {
                        ofd.InitialDirectory = phieuDir;
                    }
                }
                if (ofd.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }
                LoadFile(ofd.FileName);
            }
        }

        private void LoadFile(string path)
        {
            try
            {
                _phieu = _phieuFile.Open(path);
                _currentPath = path;
                RebuildGrid();
                btnLuu.Enabled = true;
                btnLoadLai.Enabled = true;
                btnInReport.Enabled = true;
                SetColumnButtonsEnabled(true);
                SetStatus("Đã mở phiếu: " + path + " | số cột: " + _phieu.Cot.Count);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Lỗi mở phiếu:\n" + ex.Message);
            }
        }

        private void btnPhieuMoiC1_Click(object sender, EventArgs e)
        {
            NewPhieu("CS_C1");
        }

        private void btnPhieuMoiC23_Click(object sender, EventArgs e)
        {
            NewPhieu("CS_C23");
        }

        private void NewPhieu(string maloai)
        {
            if (!EnsureCatalog())
            {
                return;
            }
            _phieu = new CsPhieuChamSocModel
            {
                Idchamsoc = NextId(),
                Maloai = maloai,
                Ngaychamsoc = DateTime.Today.ToString("yyyy-MM-dd"),
                Trangthai = 0
            };
            _phieu.Hanhchinh = new JObject();
            _phieu.Thongtinchung = new JObject();
            _phieu.Chandoandd = new JArray();
            // Bắt đầu với 1 cột trống để nhập.
            _phieu.Cot.Add(NewEmptyColumn(1));

            _currentPath = null;
            RebuildGrid();
            btnLuu.Enabled = true;
            btnLoadLai.Enabled = false;
            btnInReport.Enabled = true;
            SetColumnButtonsEnabled(true);
            SetStatus("Đã tạo phiếu mới " + maloai + " (id=" + _phieu.Idchamsoc + ")");
        }

        private CsCotThoiDiemModel NewEmptyColumn(int thutu)
        {
            return new CsCotThoiDiemModel
            {
                Thutu = (short)thutu,
                Ngay = DateTime.Today.ToString("yyyy-MM-dd"),
                Gio = "07:00",
                Giatri = new JObject(),
                Mahoa = new JObject()
            };
        }

        private long NextId()
        {
            // Cấp ID lớn hơn ID mẫu hiện tại để không đụng file mẫu.
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds % 1000000 + 2000;
        }

        // ==================== GRID ĐỘNG ====================

        private void RebuildGrid()
        {
            var table = _gridBuilder.Build(gridView, _phieu);
            gridPhieu.DataSource = table;

            // Gán editor theo dòng.
            gridView.CustomRowCellEdit -= GridView_CustomRowCellEdit;
            gridView.CustomRowCellEdit += GridView_CustomRowCellEdit;

            var loai = _ctx.GetLoaiPhieu(_phieu.Maloai);
            lblHeader.Text = string.Format(
                "{0}  |  MS {1}  |  BN {2}  |  {3}  |  số cột: {4}",
                loai.Diengiai, loai.Ms ?? "", _phieu.Mabn ?? "(chưa có)",
                (string)(_phieu.Hanhchinh != null ? _phieu.Hanhchinh["tenbn"] : null) ?? "",
                _phieu.Cot.Count);
        }

        private void GridView_CustomRowCellEdit(object sender, DevExpress.XtraGrid.Views.Grid.CustomRowCellEditEventArgs e)
        {
            var editor = _gridBuilder.ResolveEditor(gridView, e.RowHandle, e.Column);
            if (editor != null)
            {
                e.RepositoryItem = editor;
            }
        }

        // Đồng bộ giá trị từ grid về model trước khi thao tác cột / lưu / in.
        private void FlushGridToModel()
        {
            gridView.CloseEditor();
            gridView.UpdateCurrentRow();
            if (_phieu != null && _mapper != null)
            {
                _mapper.BuildModel(_phieu, gridView, _gridBuilder.Rows);
            }
        }

        // ==================== THAO TÁC CỘT ====================

        private void btnThemCot_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            FlushGridToModel();

            var loai = _ctx.GetLoaiPhieu(_phieu.Maloai);
            if (_phieu.Cot.Count >= loai.SocotIn * 5)
            {
                XtraMessageBox.Show("Đã đạt giới hạn cột demo.");
                return;
            }

            using (var dlg = new frmColumnInfo(_ctx.NhanVien, null))
            {
                if (dlg.ShowDialog(this) != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }
                var col = new CsCotThoiDiemModel
                {
                    Thutu = (short)(_phieu.Cot.Count + 1),
                    Ngay = dlg.Ngay.ToString("yyyy-MM-dd"),
                    Gio = dlg.Gio,
                    MaPhancap = dlg.MaPhancap,
                    Manv = dlg.Manv,
                    TennvSnapshot = dlg.TennvSnapshot,
                    Giatri = new JObject(),
                    Mahoa = dlg.Mahoa ?? new JObject()
                };
                _phieu.Cot.Add(col);
                RebuildGrid();
                SetStatus("Đã thêm cột " + col.Thutu);
            }
        }

        private void btnCopyCot_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            FlushGridToModel();
            if (_phieu.Cot.Count == 0)
            {
                XtraMessageBox.Show("Chưa có cột nào để copy.");
                return;
            }
            var prev = _phieu.Cot[_phieu.Cot.Count - 1];
            var clone = new CsCotThoiDiemModel
            {
                Thutu = (short)(_phieu.Cot.Count + 1),
                Ngay = prev.Ngay,
                Gio = prev.Gio,
                MaPhancap = prev.MaPhancap,
                Manv = prev.Manv,
                TennvSnapshot = prev.TennvSnapshot,
                Giatri = prev.Giatri != null ? (JObject)prev.Giatri.DeepClone() : new JObject(),
                Mahoa = prev.Mahoa != null ? (JObject)prev.Mahoa.DeepClone() : new JObject()
            };
            _phieu.Cot.Add(clone);
            RebuildGrid();
            SetStatus("Đã copy cột trước -> cột " + clone.Thutu);
        }

        private void btnSuaCot_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            var idx = SelectedColumnIndex();
            if (idx < 0)
            {
                XtraMessageBox.Show("Chọn 1 ô thuộc cột cần sửa (click vào cột C1..Cn).");
                return;
            }
            FlushGridToModel();
            var col = _phieu.Cot[idx];
            using (var dlg = new frmColumnInfo(_ctx.NhanVien, col))
            {
                if (dlg.ShowDialog(this) != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }
                col.Ngay = dlg.Ngay.ToString("yyyy-MM-dd");
                col.Gio = dlg.Gio;
                col.MaPhancap = dlg.MaPhancap;
                col.Manv = dlg.Manv;
                col.TennvSnapshot = dlg.TennvSnapshot;
                col.Mahoa = dlg.Mahoa ?? new JObject();
                RebuildGrid();
                SetStatus("Đã sửa thông tin cột " + (idx + 1));
            }
        }

        private void btnXoaCot_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            var idx = SelectedColumnIndex();
            if (idx < 0)
            {
                XtraMessageBox.Show("Chọn 1 ô thuộc cột cần xóa.");
                return;
            }
            if (XtraMessageBox.Show("Xóa cột " + (idx + 1) + "?", "Xác nhận",
                System.Windows.Forms.MessageBoxButtons.YesNo) != System.Windows.Forms.DialogResult.Yes)
            {
                return;
            }
            FlushGridToModel();
            _phieu.Cot.RemoveAt(idx);
            // Đánh lại thutu liên tục.
            for (var i = 0; i < _phieu.Cot.Count; i++)
            {
                _phieu.Cot[i].Thutu = (short)(i + 1);
            }
            RebuildGrid();
            SetStatus("Đã xóa cột. Còn " + _phieu.Cot.Count + " cột.");
        }

        // Cột được chọn dựa vào cell hiện tại (fieldname C1..Cn).
        private int SelectedColumnIndex()
        {
            var col = gridView.FocusedColumn;
            if (col == null)
            {
                return -1;
            }
            var name = col.FieldName;
            if (string.IsNullOrEmpty(name) || !name.StartsWith("C"))
            {
                return -1;
            }
            int n;
            if (int.TryParse(name.Substring(1), out n))
            {
                return n - 1;
            }
            return -1;
        }

        // ==================== LƯU / LOAD LẠI ====================

        private void btnLuu_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            FlushGridToModel();
            // P3: Validate trước khi lưu; nếu có lỗi thì KHÔNG ghi file.
            var chiTieu = _ctx.GetChiTieuApDung(_phieu.Maloai);
            var validator = new CsCareJsonDemo.Domain.Services.PhieuValidator();
            var loi = validator.Validate(_phieu, chiTieu);
            if (loi.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Không thể lưu. Vui lòng sửa các lỗi sau:");
                sb.AppendLine();
                foreach (var l in loi)
                {
                    sb.AppendLine(" - " + l.Message);
                }
                XtraMessageBox.Show(sb.ToString(), "Lỗi dữ liệu");
                SetStatus("Lưu bị chặn: " + loi.Count + " lỗi dữ liệu.");
                return;
            }
            try
            {
                var path = _phieuFile.SaveAs(_phieu);
                _currentPath = path;
                btnLoadLai.Enabled = true;
                SetStatus("Đã lưu: " + path);
                XtraMessageBox.Show("Đã lưu phiếu #" + _phieu.Idchamsoc + "\n" + path);
                // Round-trip: nạp lại từ file vừa lưu.
                LoadFile(path);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Lỗi lưu:\n" + ex.Message);
            }
        }

        private void btnLoadLai_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_currentPath))
            {
                XtraMessageBox.Show("Chưa có file để load lại. Hãy Lưu trước.");
                return;
            }
            LoadFile(_currentPath);
        }

        // ==================== IN REPORT ĐỘNG ====================

        private void btnInReport_Click(object sender, EventArgs e)
        {
            if (!EnsurePhieu())
            {
                return;
            }
            FlushGridToModel();
            try
            {
                var loai = _ctx.GetLoaiPhieu(_phieu.Maloai);
                var chiTieu = _ctx.GetChiTieuApDung(_phieu.Maloai);
                var report = new rptDynamicCare(
                    _phieu, chiTieu, _ctx,
                    loai.Layout, loai.Diengiai, loai.Ms, loai.SocotIn);

                report.CreateDocument();

                // Xuất PDF chứng minh output.
                var outputFolder = _baseFolder != null ? Path.Combine(_baseFolder, "Output") : ".";
                if (!Directory.Exists(outputFolder))
                {
                    Directory.CreateDirectory(outputFolder);
                }
                var pdfName = string.Format("report_{0}_{1}_{2:yyyyMMdd_HHmmss}.pdf",
                    _phieu.Maloai, _phieu.Idchamsoc, DateTime.Now);
                var pdfPath = Path.Combine(outputFolder, pdfName);
                report.ExportToPdf(pdfPath);
                WriteLastRun(outputFolder, pdfPath, report);

                SetStatus("Đã in report. PDF: " + pdfPath);

                using (var tool = new ReportPrintTool(report))
                {
                    tool.ShowPreviewDialog();
                }
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Lỗi in report:\n" + ex.Message);
            }
        }

        private void WriteLastRun(string outputFolder, string pdfPath, rptDynamicCare report)
        {
            try
            {
                var pages = report.Pages != null ? report.Pages.Count : 0;
                var txt = "PDF: " + pdfPath + Environment.NewLine +
                          "Loai: " + _phieu.Maloai + Environment.NewLine +
                          "So cot du lieu: " + _phieu.Cot.Count + Environment.NewLine +
                          "So trang in (runtime): " + pages + Environment.NewLine +
                          "Thoi gian: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                File.WriteAllText(Path.Combine(outputFolder, "report_last_run.txt"), txt);
            }
            catch { /* bỏ qua lỗi ghi log demo */ }
        }

        // ==================== HELPERS ====================

        private bool EnsureCatalog()
        {
            if (_ctx == null)
            {
                XtraMessageBox.Show("Chưa nạp danh mục. Bấm 'Mở danh mục' và chọn thư mục DemoData/Tables.");
                return false;
            }
            return true;
        }

        private bool EnsurePhieu()
        {
            if (_phieu == null)
            {
                XtraMessageBox.Show("Chưa có phiếu. Mở phiếu JSON hoặc tạo phiếu mới.");
                return false;
            }
            return true;
        }

        private void SetColumnButtonsEnabled(bool enabled)
        {
            btnThemCot.Enabled = enabled;
            btnCopyCot.Enabled = enabled;
            btnSuaCot.Enabled = enabled;
            btnXoaCot.Enabled = enabled;
        }

        private void SetStatus(string text)
        {
            statusBar.Text = text;
        }

        // Tìm thư mục DemoData: đi ngược từ thư mục app tới khi gặp DemoData.
        private string ResolveDemoDataFolder()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (var i = 0; i < 8 && dir != null; i++)
            {
                var candidate = Path.Combine(dir.FullName, "DemoData");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }
            return null;
        }
    }

    // Wrapper nhỏ cho FolderBrowserDialog để set thư mục khởi đầu.
    internal sealed class FolderBrowserDialogWrapper : IDisposable
    {
        private readonly System.Windows.Forms.FolderBrowserDialog _dlg;

        public FolderBrowserDialogWrapper()
        {
            _dlg = new System.Windows.Forms.FolderBrowserDialog();
        }

        public string Show(string description, string startPath)
        {
            _dlg.Description = description;
            if (!string.IsNullOrEmpty(startPath) && Directory.Exists(startPath))
            {
                _dlg.SelectedPath = startPath;
            }
            return _dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK ? _dlg.SelectedPath : null;
        }

        public void Dispose()
        {
            _dlg.Dispose();
        }
    }
}
