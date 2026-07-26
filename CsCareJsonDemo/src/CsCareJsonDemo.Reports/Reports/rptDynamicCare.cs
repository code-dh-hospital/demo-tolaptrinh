using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Reports.Services;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace CsCareJsonDemo.Reports.Reports
{
    // XtraReport dựng động (spec §6): số cột thay đổi runtime nên KHÔNG dùng report thiết kế cứng.
    // Cách làm: mỗi runtime page = 1 tờ (1 ngày, tối đa socot_in cột) -> tạo 1 XRTable bằng code.
    // Không lưu "toso" trong dữ liệu; số tờ chỉ tính lúc in.
    public sealed class rptDynamicCare : XtraReport
    {
        private readonly CsPhieuChamSocModel _phieu;
        private readonly List<ChiTieuModel> _chiTieu;
        private readonly int _socotIn;
        private readonly ReportPagingService _paging;
        private readonly ReportValueRenderer _renderer;
        private readonly ICatalogResolver _resolver;
        private readonly string _layout;
        private readonly string _tenLoai;
        private readonly string _msBieuMau;

        private const float LabelNhomWidth = 130f;
        private const float LabelChiTieuWidth = 200f;
        private const float MinValueWidth = 70f;

        // resolver: nối vào DemoDataContext để render mã -> diễn giải.
        // chiTieu: danh sách chỉ tiêu áp dụng cho loại phiếu, đã sắp thứ tự.
        public rptDynamicCare(
            CsPhieuChamSocModel phieu,
            List<ChiTieuModel> chiTieu,
            ICatalogResolver resolver,
            string layout,
            string tenLoai,
            string msBieuMau,
            int socotIn)
        {
            _phieu = phieu;
            _chiTieu = chiTieu ?? new List<ChiTieuModel>();
            _resolver = resolver;
            _layout = layout;
            _tenLoai = tenLoai;
            _msBieuMau = msBieuMau;
            _socotIn = socotIn > 0 ? socotIn : 4;
            _paging = new ReportPagingService();
            _renderer = new ReportValueRenderer(resolver);

            InitLayout();
            BuildPages();
        }

        private void InitLayout()
        {
            Landscape = true;
            PaperKind = System.Drawing.Printing.PaperKind.A4;
            Margins = new System.Drawing.Printing.Margins(40, 40, 40, 40);
            Font = new Font("Times New Roman", 8f);
            Name = "rptDynamicCare";
        }

        // Mỗi runtime page: header + bảng ma trận + khối chân trang.
        // Dùng ReportHeaderBand cho tờ đầu, còn lại chèn PageBreak giữa các bảng.
        private void BuildPages()
        {
            var pages = _paging.SplitByDayAndColumn(_phieu, _socotIn);
            var detail = new DetailBand { HeightF = 1f };
            Bands.Add(detail);

            var totalPages = pages.Count;
            for (var i = 0; i < totalPages; i++)
            {
                var page = pages[i];
                var top = 0f;

                var container = new XRPanel
                {
                    LocationF = new PointF(0, 0),
                    WidthF = GetPageWidth(),
                    CanGrow = true,
                    KeepTogether = true
                };
                if (i > 0)
                {
                    //container.PageBreak = PageBreak.BeforeBand;
                }

                top = AddHeader(container, page, i + 1, totalPages, top);
                top = AddMatrix(container, page, top);
                top = AddFooter(container, page, top);

                container.HeightF = top;
                detail.Controls.Add(container);
            }
        }

        private float GetPageWidth()
        {
            // A4 ngang ~ 1169px @96dpi trừ margin.
            return 1100f;
        }

        // ---- Header lặp mỗi tờ ----
        private float AddHeader(XRPanel host, ReportPageModel page, int soTo, int tongTo, float top)
        {
            var hc = _phieu.Hanhchinh;
            string tenbn = Str(hc, "tenbn");
            string ms = _msBieuMau ?? Str(hc, "ms");
            string tenkhoa = Str(hc, "tenkhoa");
            string phong = Str(hc, "phong");
            string giuong = Str(hc, "giuong");
            string chandoan = Str(hc, "chandoan");
            string ngaysinh = Str(hc, "ngaysinh");
            string gioitinh = Str(hc, "gioitinh");

            AddLabel(host, tenkhoa, 0, top, 500, 16, true, false, 9f);
            AddLabel(host, "MS: " + (ms ?? ""), GetPageWidth() - 260, top, 120, 16, false, true, 8f);
            AddLabel(host, "IDBN: " + (_phieu.Mabn ?? ""), GetPageWidth() - 130, top, 130, 16, false, true, 8f);
            top += 18;

            AddLabel(host, _tenLoai + "  —  Tờ " + soTo + "/" + tongTo, 0, top, GetPageWidth(), 20, true, false, 12f, true);
            top += 24;

            AddLabel(host, "Họ tên NB: " + tenbn + "    Ngày sinh: " + ngaysinh + "    Giới tính: " + gioitinh,
                0, top, GetPageWidth(), 16, false, false, 8f);
            top += 16;
            AddLabel(host, "Phòng: " + phong + "    Giường: " + giuong + "    MABA: " + (_phieu.Maba ?? "") + "    Ngày chăm sóc: " + FmtDate(page.Ngay),
                0, top, GetPageWidth(), 16, false, false, 8f);
            top += 16;
            AddLabel(host, "Chẩn đoán: " + chandoan, 0, top, GetPageWidth(), 16, false, false, 8f);
            top += 20;
            return top;
        }

        // ---- Bảng ma trận runtime ----
        private float AddMatrix(XRPanel host, ReportPageModel page, float top)
        {
            var cot = page.Cot;
            var valueWidth = ComputeValueWidth(cot.Count);
            var table = new XRTable
            {
                LocationF = new PointF(0, top),
                WidthF = LabelNhomWidth + LabelChiTieuWidth + valueWidth * cot.Count,
                Borders = BorderSide.All,
                Font = new Font("Times New Roman", 8f)
            };

            // Dòng "Ngày"
            table.Rows.Add(BuildTimeRow("Ngày", cot, c => FmtDate(SafeDate(c.Ngay)), valueWidth, true));
            // Dòng "Giờ"
            table.Rows.Add(BuildTimeRow("Giờ", cot, c => c.Gio ?? "", valueWidth, true));
            // Dòng phân cấp CS (chỉ có ý nghĩa với Cấp 2-3, vẫn in để bám mẫu)
            if (string.Equals(_layout, "C23", StringComparison.OrdinalIgnoreCase))
            {
                table.Rows.Add(BuildTimeRow("Phân cấp CS", cot,
                    c => _resolver.RenderGiaTri("PCCS", c.MaPhancap), valueWidth, false));
            }

            // Các dòng chỉ tiêu theo thứ tự metadata
            string nhomTruoc = null;
            foreach (var ct in _chiTieu)
            {
                var row = new XRTableRow { Font = new Font("Times New Roman", 8f) };
                var tenNhom = _resolver != null ? _resolver.TenNhom(ct.Manhom) : ct.Manhom;
                row.Cells.Add(BuildCell(tenNhom == nhomTruoc ? "" : tenNhom, LabelNhomWidth, true, false));
                var nhan = ct.Diengiai + (string.IsNullOrEmpty(ct.Donvi) ? "" : " (" + ct.Donvi + ")");
                row.Cells.Add(BuildCell(nhan, LabelChiTieuWidth, false, false));
                foreach (var c in cot)
                {
                    var val = _renderer.RenderCell(ct, c.Giatri);
                    row.Cells.Add(BuildCell(val, valueWidth, false, true));
                }
                table.Rows.Add(row);
                nhomTruoc = tenNhom;
            }

            // Dòng mã hóa can thiệp theo cột
            var rowMh = new XRTableRow { Font = new Font("Times New Roman", 8f) };
            rowMh.Cells.Add(BuildCell("Can thiệp (mã hóa)", LabelNhomWidth + LabelChiTieuWidth, true, false));
            foreach (var c in cot)
            {
                rowMh.Cells.Add(BuildCell(_renderer.RenderMaHoaCot(c), valueWidth, false, true));
            }
            table.Rows.Add(rowMh);

            // Dòng ký tên điều dưỡng
            var rowKy = new XRTableRow { HeightF = 40, Font = new Font("Times New Roman", 8f) };
            rowKy.Cells.Add(BuildCell("Điều dưỡng thực hiện", LabelNhomWidth + LabelChiTieuWidth, false, false));
            foreach (var c in cot)
            {
                var ten = !string.IsNullOrEmpty(c.TennvSnapshot)
                    ? c.TennvSnapshot
                    : (_resolver != null ? _resolver.TenNhanVien(c.Manv) : c.Manv);
                rowKy.Cells.Add(BuildCell(ten, valueWidth, false, true));
            }
            table.Rows.Add(rowKy);

            // Gộp 2 cột nhãn ở dòng thời gian / mã hóa / ký tên (cell đầu đã set width lớn)
            host.Controls.Add(table);
            // XRTable tự tính HeightF sau khi add rows; ước lượng để dời con trỏ.
            float estRowH = 16f;
            float rows = 2 + (_chiTieu.Count) + 2 + (string.Equals(_layout, "C23", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
            float memoBonus = 0;
            // MEMO dòng cao hơn
            memoBonus += _chiTieu.Count(x => x.Kieunhap == "MEMO") * 20f;
            var height = rows * estRowH + memoBonus + 40f /*ky ten*/;
            table.HeightF = height;
            return top + height + 12f;
        }

        // ---- Footer: nội dung mã hóa + chẩn đoán ĐD ----
        private float AddFooter(XRPanel host, ReportPageModel page, float top)
        {
            var noiDungMaHoa = _renderer.RenderNoiDungMaHoa(page.Cot);
            if (!string.IsNullOrEmpty(noiDungMaHoa))
            {
                AddLabel(host, "Nội dung mã hóa:", 0, top, GetPageWidth(), 14, true, false, 8f);
                top += 14;
                var lbl = AddLabel(host, noiDungMaHoa, 0, top, GetPageWidth(), 14, false, false, 8f);
                lbl.CanGrow = true;
                lbl.Multiline = true;
                var lines = noiDungMaHoa.Split('\n').Length;
                top += Math.Max(1, lines) * 14f + 4f;
            }

            // Chẩn đoán điều dưỡng (từ header phiếu, in ở tờ)
            if (_phieu.Chandoandd != null && _phieu.Chandoandd.Count > 0)
            {
                AddLabel(host, "Chẩn đoán điều dưỡng / Mục tiêu:", 0, top, GetPageWidth(), 14, true, false, 8f);
                top += 14;
                foreach (var item in _phieu.Chandoandd)
                {
                    var stt = (string)item["stt"];
                    var cd = (string)item["chandoan"];
                    var mt = (string)item["muctieu"];
                    var text = "- " + (cd ?? "") + (string.IsNullOrEmpty(mt) ? "" : "  →  Mục tiêu: " + mt);
                    var l = AddLabel(host, text, 10, top, GetPageWidth() - 10, 14, false, false, 8f);
                    l.CanGrow = true;
                    l.Multiline = true;
                    top += 14f;
                }
            }
            return top + 10f;
        }

        // ================= Helpers =================

        private float ComputeValueWidth(int soCot)
        {
            if (soCot <= 0)
            {
                return MinValueWidth;
            }
            var avail = GetPageWidth() - LabelNhomWidth - LabelChiTieuWidth;
            var w = avail / soCot;
            return w < MinValueWidth ? MinValueWidth : w;
        }

        private XRTableRow BuildTimeRow(string label, List<CsCotThoiDiemModel> cot,
            Func<CsCotThoiDiemModel, string> selector, float valueWidth, bool bold)
        {
            var row = new XRTableRow { Font = new Font("Times New Roman", 8f) };
            row.Cells.Add(BuildCell(label, LabelNhomWidth + LabelChiTieuWidth, true, false));
            foreach (var c in cot)
            {
                row.Cells.Add(BuildCell(selector(c), valueWidth, bold, true));
            }
            return row;
        }

        private XRTableCell BuildCell(string text, float width, bool bold, bool center)
        {
            var cell = new XRTableCell
            {
                Text = text ?? "",
                WidthF = width,
                Borders = BorderSide.All,
                Multiline = true,
                CanGrow = true,
                Padding = new PaddingInfo(2, 2, 1, 1),
                TextAlignment = center ? TextAlignment.MiddleCenter : TextAlignment.MiddleLeft
            };
            if (bold)
            {
                cell.Font = new Font("Times New Roman", 8f, FontStyle.Bold);
            }
            return cell;
        }

        private XRLabel AddLabel(XRPanel host, string text, float x, float y, float w, float h,
            bool bold, bool alignRight, float size, bool center = false)
        {
            var lbl = new XRLabel
            {
                Text = text ?? "",
                LocationF = new PointF(x, y),
                SizeF = new SizeF(w, h),
                Font = new Font("Times New Roman", size, bold ? FontStyle.Bold : FontStyle.Regular),
                TextAlignment = center ? TextAlignment.MiddleCenter : (alignRight ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft)
            };
            host.Controls.Add(lbl);
            return lbl;
        }

        private static string Str(Newtonsoft.Json.Linq.JObject obj, string key)
        {
            if (obj == null)
            {
                return "";
            }
            var t = obj[key];
            return t == null ? "" : (string)t;
        }

        private static DateTime SafeDate(string s)
        {
            try { return DateUtil.ParseDate(s); }
            catch { return DateTime.MinValue; }
        }

        private static string FmtDate(DateTime d)
        {
            return d == DateTime.MinValue ? "" : d.ToString("dd/MM/yyyy");
        }
    }
}
