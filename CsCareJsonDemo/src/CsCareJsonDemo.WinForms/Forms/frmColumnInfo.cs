using System;
using System.Collections.Generic;
using System.Globalization;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using DevExpress.XtraEditors;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.WinForms.Forms
{
    // Dialog nhập/sửa thông tin 1 cột thời điểm: Ngày, Giờ, Phân cấp CS, Điều dưỡng ký,
    // và (P2) Mã can thiệp T/XN/CLS/C/TV nhập dạng gọn "T:1,6 | C:C2,C3 | TV:4,10".
    public partial class frmColumnInfo : XtraForm
    {
        public DateTime Ngay { get; private set; }
        public string Gio { get; private set; }
        public string MaPhancap { get; private set; }
        public string Manv { get; private set; }
        public string TennvSnapshot { get; private set; }
        // P2: mã can thiệp đã parse thành JObject (nguồn cho khối "Nội dung mã hóa" của report).
        public JObject Mahoa { get; private set; }

        private readonly List<NhanVienModel> _nhanVien;
        private readonly MaHoaParser _mahoaParser = new MaHoaParser();

        // Ô nhập mã can thiệp tạo bằng code để không phải sửa Designer.
        private LabelControl _lblMahoa;
        private MemoEdit _txtMahoa;

        public frmColumnInfo(List<NhanVienModel> nhanVien, CsCotThoiDiemModel existing)
        {
            InitializeComponent();
            _nhanVien = nhanVien ?? new List<NhanVienModel>();

            lookNhanVien.Properties.DataSource = _nhanVien;
            lookNhanVien.Properties.DisplayMember = "Ten";
            lookNhanVien.Properties.ValueMember = "Manv";
            lookNhanVien.Properties.PopulateColumns();

            BuildMahoaEditor();

            Mahoa = new JObject();

            if (existing != null)
            {
                try { dateNgay.DateTime = existing.NgayDate(); }
                catch { dateNgay.DateTime = DateTime.Today; }
                txtGio.Text = existing.Gio;
                txtPhancap.Text = existing.MaPhancap;
                lookNhanVien.EditValue = existing.Manv;
                if (existing.Mahoa != null)
                {
                    Mahoa = (JObject)existing.Mahoa.DeepClone();
                    _txtMahoa.Text = _mahoaParser.ToText(existing.Mahoa);
                }
            }
            else
            {
                dateNgay.DateTime = DateTime.Today;
                txtGio.Text = "07:00";
            }
        }

        // Thêm label + memo nhập mã can thiệp vào cuối form (dưới các control có sẵn).
        private void BuildMahoaEditor()
        {
            _lblMahoa = new LabelControl
            {
                Text = "Mã can thiệp (VD: T:1,6 | C:C2,C3 | TV:4,10):",
                Location = new System.Drawing.Point(12, 132),
                AutoSizeMode = LabelAutoSizeMode.None,
                Width = 320
            };
            _txtMahoa = new MemoEdit
            {
                Location = new System.Drawing.Point(12, 152),
                Size = new System.Drawing.Size(320, 48)
            };
            Controls.Add(_lblMahoa);
            Controls.Add(_txtMahoa);

            // Nới chiều cao form nếu cần để lộ ô nhập.
            if (ClientSize.Height < 250)
            {
                ClientSize = new System.Drawing.Size(Math.Max(ClientSize.Width, 350), 250);
            }
            // Đẩy nút OK/Cancel xuống dưới ô mã hóa (nếu tìm thấy).
            RepositionButtons();
        }

        private void RepositionButtons()
        {
            foreach (System.Windows.Forms.Control c in Controls)
            {
                var sb = c as SimpleButton;
                if (sb != null)
                {
                    sb.Top = 210;
                }
            }
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            TimeSpan ts;
            if (!TimeSpan.TryParseExact((txtGio.Text ?? "").Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out ts))
            {
                XtraMessageBox.Show("Giờ không hợp lệ. Định dạng HH:mm, ví dụ 07:00.");
                DialogResult = System.Windows.Forms.DialogResult.None;
                return;
            }

            Ngay = dateNgay.DateTime.Date;
            Gio = ts.ToString(@"hh\:mm");
            MaPhancap = (txtPhancap.Text ?? "").Trim();
            Manv = Convert.ToString(lookNhanVien.EditValue);

            var nv = _nhanVien.Find(x => x.Manv == Manv);
            TennvSnapshot = nv != null ? nv.HienThi() : Manv;

            // P2: parse chuỗi mã can thiệp -> JObject.
            Mahoa = _mahoaParser.Parse(_txtMahoa != null ? _txtMahoa.Text : null);

            DialogResult = System.Windows.Forms.DialogResult.OK;
        }
    }
}
