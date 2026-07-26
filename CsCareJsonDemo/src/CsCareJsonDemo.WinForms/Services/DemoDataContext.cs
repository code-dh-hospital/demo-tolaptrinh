using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using CsCareJsonDemo.Reports.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.WinForms.Services
{
    // Nạp toàn bộ danh mục JSONC và cung cấp truy vấn metadata cho form/report.
    // - ICatalogResolver: để Reports (rptDynamicCare) render mã -> diễn giải mà không phụ thuộc WinForms.
    // - IGiaTriCatalog: để ValueTokenMapper (Domain) tra danh mục giá trị mà không phụ thuộc WinForms.
    public sealed class DemoDataContext : ICatalogResolver, IGiaTriCatalog
    {
        private readonly JsoncFileService _jsonc;

        public List<BenhNhanModel> BenhNhan { get; private set; }
        public List<QtDieuTriModel> QtDieuTri { get; private set; }
        public List<NhanVienModel> NhanVien { get; private set; }
        public List<NhomModel> Nhom { get; private set; }
        public List<ChiTieuModel> ChiTieu { get; private set; }
        public List<GiaTriModel> GiaTri { get; private set; }
        public List<MaHoaModel> MaHoa { get; private set; }

        public DemoDataContext(JsoncFileService jsonc)
        {
            _jsonc = jsonc;
            BenhNhan = new List<BenhNhanModel>();
            QtDieuTri = new List<QtDieuTriModel>();
            NhanVien = new List<NhanVienModel>();
            Nhom = new List<NhomModel>();
            ChiTieu = new List<ChiTieuModel>();
            GiaTri = new List<GiaTriModel>();
            MaHoa = new List<MaHoaModel>();
        }

        public void LoadAll(string tablesFolder)
        {
            BenhNhan = _jsonc.Read<List<BenhNhanModel>>(Path.Combine(tablesFolder, "current.dmbenhnhan.jsonc"));
            QtDieuTri = _jsonc.Read<List<QtDieuTriModel>>(Path.Combine(tablesFolder, "current.qtdieutri.jsonc"));
            NhanVien = _jsonc.Read<List<NhanVienModel>>(Path.Combine(tablesFolder, "current.dmnhanvien.jsonc"));
            Nhom = _jsonc.Read<List<NhomModel>>(Path.Combine(tablesFolder, "cs_dm_nhom.jsonc"));
            ChiTieu = _jsonc.Read<List<ChiTieuModel>>(Path.Combine(tablesFolder, "cs_dm_chitieu.jsonc"));
            GiaTri = _jsonc.Read<List<GiaTriModel>>(Path.Combine(tablesFolder, "cs_dm_giatri.jsonc"));
            MaHoa = _jsonc.Read<List<MaHoaModel>>(Path.Combine(tablesFolder, "cs_dm_mahoa.jsonc"));
        }

        // Lấy cấu hình loại phiếu từ cs_dm_giatri[type=LOAIPHIEU].
        public LoaiPhieuInfo GetLoaiPhieu(string maloai)
        {
            var g = GiaTri.FirstOrDefault(x =>
                x.Xoa == 0 && x.Type == "LOAIPHIEU" &&
                string.Equals(x.Maso, maloai, StringComparison.Ordinal));
            if (g == null)
            {
                throw new InvalidOperationException("Không tìm thấy LOAIPHIEU cho maloai=" + maloai);
            }
            var tt = g.Thuoctinh ?? new JObject();
            return new LoaiPhieuInfo
            {
                Maso = g.Maso,
                Diengiai = g.Diengiai,
                Ms = (string)tt["ms"],
                Layout = (string)tt["layout"],
                SocotIn = tt["socot_in"] != null ? (int)tt["socot_in"] : 4
            };
        }

        // Lọc chỉ tiêu áp dụng cho loại phiếu, sắp theo thứ tự apdung[maloai].
        public List<ChiTieuModel> GetChiTieuApDung(string maloai)
        {
            return ChiTieu
                .Where(c => c.Xoa == 0 && c.Apdung != null && c.Apdung.ContainsKey(maloai))
                .OrderBy(c => c.Apdung[maloai])
                .ToList();
        }

        public NhomModel GetNhom(string manhom)
        {
            return Nhom.FirstOrDefault(n => n.Maso == manhom && n.Xoa == 0);
        }

        // Tên nhóm hiển thị: nếu là nhóm con thì ghép "Cha / Con".
        public string GetTenNhomDayDu(string manhom)
        {
            var n = GetNhom(manhom);
            if (n == null)
            {
                return manhom;
            }
            if (!string.IsNullOrEmpty(n.MasoCha))
            {
                var cha = GetNhom(n.MasoCha);
                if (cha != null)
                {
                    return cha.Diengiai + " / " + n.Diengiai;
                }
            }
            return n.Diengiai;
        }

        // Danh sách giá trị của 1 type danh mục (cho editor lookup).
        public IList<GiaTriModel> GetGiaTriTheoType(string type)
        {
            return GiaTri
                .Where(v => v.Xoa == 0 && v.Type == type)
                .ToList();
        }

        // Mã danh mục -> diễn giải (render report/display grid).
        public string RenderGiaTri(string type, string ma)
        {
            if (string.IsNullOrEmpty(ma))
            {
                return string.Empty;
            }
            var v = GiaTri.FirstOrDefault(x => x.Xoa == 0 && x.Type == type && x.Maso == ma);
            return v != null ? v.Diengiai : ma;
        }

        // Mã can thiệp -> diễn giải.
        public string RenderMaHoa(string nhom, string ma)
        {
            var m = MaHoa.FirstOrDefault(x => x.Xoa == 0 && x.Nhom == nhom && x.Maso == ma);
            return m != null ? m.Diengiai : ma;
        }

        public NhanVienModel GetNhanVien(string manv)
        {
            return NhanVien.FirstOrDefault(x => x.Manv == manv);
        }

        public QtDieuTriModel GetDieuTri(string mabn, string makb, string maba)
        {
            return QtDieuTri.FirstOrDefault(x =>
                x.Mabn == mabn &&
                (makb == null || x.Makb == makb) &&
                (maba == null || x.Maba == maba));
        }

        // ===== ICatalogResolver (cho Reports) =====

        // Tên nhóm hiển thị đầy đủ (adapter -> GetTenNhomDayDu).
        public string TenNhom(string manhom)
        {
            return GetTenNhomDayDu(manhom);
        }

        // Tên nhân viên hiển thị theo manv.
        public string TenNhanVien(string manv)
        {
            var nv = GetNhanVien(manv);
            return nv != null ? nv.HienThi() : manv;
        }

        // Tra chỉ tiêu theo mã (dùng khi report cần metadata bổ sung).
        public ChiTieuModel FindChiTieu(string maso)
        {
            return ChiTieu.FirstOrDefault(x => x.Xoa == 0 && x.Maso == maso);
        }
    }
}
