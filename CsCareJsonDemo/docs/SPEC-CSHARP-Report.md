# SPEC-CSHARP-Report — Thông số kỹ thuật Report & Trang in

> **Stack:** DevExpress XtraReports 17.1 · .NET Framework 4.5 · C# 5/6 · Newtonsoft.Json 13.0.3  
> **Nguồn sự thật:** `docs/Plan/PLAN.md` (PLAN v3 + TECH-02) + codebase hiện tại  
> **Mục tiêu:** Nhìn vào tài liệu này có thể áp vào hệ thống hiện tại

---

## Mục lục

1. [Điểm mấu chốt từ codebase hiện tại](#1-điểm-mấu-chốt-từ-codebase-hiện-tại)
2. [Kiến trúc report và luồng xử lý](#2-kiến-trúc-report-và-luồng-xử-lý)
3. [Thuật toán tự tách tờ](#3-thuật-toán-tự-tách-tờ)
4. [Dựng report runtime](#4-dựng-report-runtime)
5. [Render giá trị](#5-render-giá-trị)
6. [Layout Cấp 1 và Cấp 2-3](#6-layout-cấp-1-và-cấp-2-3)
7. [Chữ ký và nhân viên](#7-chữ-ký-và-nhân-viên)
8. [Preview, print và PDF](#8-preview-print-và-pdf)
9. [Test report độc lập từ JSON](#9-test-report-độc-lập-từ-json)
10. [Áp vào hệ thống hiện tại](#10-áp-vào-hệ-thống-hiện-tại)

---

## 1. Điểm mấu chốt từ codebase hiện tại

### 1.1 Report structure (đã có)

```
CsCareJsonDemo.Reports/
├── Reports/
│   └── rptDynamicCare.cs           ← XtraReport duy nhất, dựng runtime cho cả C1 + C23
├── Services/
│   ├── ReportPagingService.cs      ← Tự tách tờ theo ngày + socot_in
│   └── ReportValueRenderer.cs      ← Render mã -> diễn giải, khối "Nội dung mã hóa"
└── (Models nằm trong Domain)
```

### 1.2 Nguyên tắc đã chốt

| Nguyên tắc | Chi tiết |
|---|---|
| **Không thiết kế cứng** | Số cột thay đổi (4 → 12) nên KHÔNG dùng report thiết kế cứng. Dựng `XRTable` bằng code từ metadata + số cột thực tế. |
| **Không lưu `toso`** | Số tờ chỉ tính runtime trong `ReportPagingService`. Không có cột `toso` trong database. |
| **2 nguồn dữ liệu** | (1) JSON từ database qua `cs_get_phieuchamsoc`. (2) File JSON độc lập để test report không cần DB. |
| **Cùng 1 class** | `rptDynamicCare` chạy cả 2 loại phiếu (C1 + C23), chỉ khác `layout` đọc từ `thuoctinh`. |
| **Snapshot** | Header đọc từ `hanhchinh` jsonb, không join database trong report. |
| **Tách ngày trước, chia cột sau** | Không trộn cột các ngày khác nhau vào cùng 1 page. |

### 1.3 DTO report hiện tại

**`ReportPageModel` (1 tờ runtime):**

```csharp
// Từ ReportPagingService.cs
public class ReportPageModel
{
    public int RuntimePageNumber { get; set; }      // chỉ tồn tại runtime, không serialize DB
    public DateTime Ngay { get; set; }
    public List<CsCotThoiDiemModel> Cot { get; set; }  // subset cột của page này
    public CsPhieuChamSocModel Phieu { get; set; }
}
```

**`ICatalogResolver` (interface nối Reports ↔ DemoDataContext):**

```csharp
// Từ ReportValueRenderer.cs
public interface ICatalogResolver
{
    string RenderGiaTri(string type, string ma);     // mã danh mục -> diễn giải
    string RenderMaHoa(string nhom, string ma);      // mã can thiệp -> diễn giải
    ChiTieuModel FindChiTieu(string maso);
    string TenNhom(string manhom);                   // tên nhóm hiển thị (cha/con)
    string TenNhanVien(string manv);                 // tên nhân viên hiển thị
}
```

> `DemoDataContext` implement cả `ICatalogResolver` lẫn `IGiaTriCatalog`, nên Reports không phụ thuộc WinForms.

---

## 2. Kiến trúc report và luồng xử lý

### 2.1 Luồng tổng thể

```
[JSON phiếu (từ DB hoặc file)]
  ↓
[ReportSnapshotBuilder — deserialize + validate]
  ↓
[ReportPagingService.SplitByDayAndColumn(phieu, socotIn)]
  ↓  → List<ReportPageModel>
  ↓
[rptDynamicCare — mỗi page = 1 tờ]
  ↓  → XRTable runtime
  ↓
[ReportPrintTool.ShowPreviewDialog() / ExportToPdf()]
```

### 2.2 Khởi tạo report (code thực tế)

```csharp
// Từ frmDemoPhieuChamSoc.cs — btnInReport_Click
private void btnInReport_Click(object sender, EventArgs e)
{
    FlushGridToModel();

    var loai = _ctx.GetLoaiPhieu(_phieu.Maloai);      // cs_dm_giatri[type=LOAIPHIEU]
    var chiTieu = _ctx.GetChiTieuApDung(_phieu.Maloai);
    var report = new rptDynamicCare(
        _phieu, chiTieu, _ctx,                        // ICatalogResolver
        loai.Layout, loai.Diengiai, loai.Ms, loai.SocotIn);

    report.CreateDocument();

    // Xuất PDF
    var pdfPath = Path.Combine(outputFolder, pdfName);
    report.ExportToPdf(pdfPath);

    // Preview
    using (var tool = new ReportPrintTool(report))
    {
        tool.ShowPreviewDialog();
    }
}
```

### 2.3 Constructor rptDynamicCare

```csharp
// Từ rptDynamicCare.cs
public rptDynamicCare(
    CsPhieuChamSocModel phieu,
    List<ChiTieuModel> chiTieu,
    ICatalogResolver resolver,
    string layout,        // "C1" | "C23"
    string tenLoai,       // "Phiếu theo dõi và chăm sóc (Cấp 2-3)"
    string msBieuMau,     // "38/BV2"
    int socotIn)          // 4 (C23) hoặc 9 (C1)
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

    InitLayout();    // A4 ngang, margin, font
    BuildPages();    // dựng từng tờ runtime
}
```

### 2.4 Page setup

```csharp
private void InitLayout()
{
    Landscape = true;                                    // A4 ngang
    PaperKind = System.Drawing.Printing.PaperKind.A4;
    Margins = new System.Drawing.Printing.Margins(40, 40, 40, 40);  // ~15/15/10/10mm
    Font = new Font("Times New Roman", 8f);
    Name = "rptDynamicCare";
}
```

---

## 3. Thuật toán tự tách tờ

### 3.1 Yêu cầu nghiệp vụ

- **Tờ số không lưu** trong database.
- Số cột in lấy từ cấu hình loại phiếu trong `cs_dm_giatri` type `LOAIPHIEU`, field `thuoctinh.socot_in`.
- VD `socot_in=4`, có 10 cột cùng ngày → 3 tờ.
- **Tách ngày trước, chia nhóm cột sau.**
- Sort theo `ngay`, `gio`, `thutu`.
- Không trộn cột các ngày khác nhau.
- Mỗi page có cùng header bệnh nhân nhưng chỉ chứa subset cột của page.

### 3.2 Code thực tế

```csharp
// Từ ReportPagingService.cs
public IList<ReportPageModel> SplitByDayAndColumn(CsPhieuChamSocModel phieu, int socotIn)
{
    if (socotIn <= 0) socotIn = 1;

    var result = new List<ReportPageModel>();
    var sorted = phieu.Cot
        .OrderBy(x => x.NgayDate().Date)
        .ThenBy(x => x.GioTime())
        .ThenBy(x => x.Thutu)
        .ToList();

    var pageNo = 1;
    foreach (var day in sorted.GroupBy(x => x.NgayDate().Date))
    {
        var cols = day.ToList();
        for (var i = 0; i < cols.Count; i += socotIn)
        {
            result.Add(new ReportPageModel
            {
                RuntimePageNumber = pageNo++,
                Ngay = day.Key,
                Cot = cols.Skip(i).Take(socotIn).ToList(),
                Phieu = phieu
            });
        }
    }
    return result;
}
```

### 3.3 Ví dụ kiểm thử

**Input 1:**
```
2026-03-31: 07:00, 08:00, 09:00, 10:00, 11:00, 12:00, 13:00, 14:00, 15:00, 16:00
socot_in = 4
```

**Expected:**
```
Page 1: 07, 08, 09, 10
Page 2: 11, 12, 13, 14
Page 3: 15, 16
```

**Input 2:**
```
2026-03-31: 07:00, 10:00, 13:00, 19:00
2026-04-01: 07:00, 10:00, 13:00, 19:00
socot_in = 4
```

**Expected:** 2 page groups, mỗi ngày 1 page; không gộp thành 2 page theo toàn bộ danh sách.

### 3.4 Cảnh báo

- Cột không có giá trị vẫn tính là 1 cột (tồn tại trong dữ liệu thời điểm).
- User bỏ chọn cột → chỉ report subset; database không đổi.
- Thiếu `socot_in` → dừng report, báo cấu hình loại phiếu chưa đầy đủ.

---

## 4. Dựng report runtime

### 4.1 BuildPages — mỗi page = 1 tờ

```csharp
// Từ rptDynamicCare.cs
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

        top = AddHeader(container, page, i + 1, totalPages, top);  // header lặp mỗi tờ
        top = AddMatrix(container, page, top);                      // bảng ma trận
        top = AddFooter(container, page, top);                     // nội dung mã hóa + chẩn đoán ĐD

        container.HeightF = top;
        detail.Controls.Add(container);
    }
}
```

### 4.2 Header lặp mỗi tờ

```csharp
private float AddHeader(XRPanel host, ReportPageModel page, int soTo, int tongTo, float top)
{
    var hc = _phieu.Hanhchinh;  // snapshot jsonb
    string tenbn = Str(hc, "tenbn");
    string ms = _msBieuMau ?? Str(hc, "ms");
    string tenkhoa = Str(hc, "tenkhoa");
    // ... (xem đầy đủ trong rptDynamicCare.cs)

    AddLabel(host, tenkhoa, 0, top, 500, 16, true, false, 9f);
    AddLabel(host, "MS: " + ms, GetPageWidth() - 260, top, 120, 16, false, true, 8f);
    AddLabel(host, "IDBN: " + _phieu.Mabn, GetPageWidth() - 130, top, 130, 16, false, true, 8f);
    top += 18;

    AddLabel(host, _tenLoai + "  —  Tờ " + soTo + "/" + tongTo, 0, top, GetPageWidth(), 20, true, false, 12f, true);
    top += 24;

    AddLabel(host, "Họ tên NB: " + tenbn + "    Ngày sinh: " + ngaysinh + "    Giới tính: " + gioitinh,
        0, top, GetPageWidth(), 16, false, false, 8f);
    top += 16;
    AddLabel(host, "Phòng: " + phong + "    Giường: " + giuong + "    MABA: " + _phieu.Maba +
        "    Ngày chăm sóc: " + FmtDate(page.Ngay),
        0, top, GetPageWidth(), 16, false, false, 8f);
    top += 16;
    AddLabel(host, "Chẩn đoán: " + chandoan, 0, top, GetPageWidth(), 16, false, false, 8f);
    top += 20;
    return top;
}
```

**Header đọc từ đâu:**

| Ô trên giấy | Lấy từ đâu |
|---|---|
| KHOA NỘI TỔNG HỢP | `phieu.hanhchinh->>'tenkhoa'` |
| MS: 38/BV2 | `dmcs_giatri.thuoctinh->>'ms'` (type=`LOAIPHIEU`) hoặc tham số `msBieuMau` |
| MABA / IDBN | `phieu.maba` / `hanhchinh->>'idbn'` |
| Tờ số: 2/3 | `page.RuntimePageNumber` / `totalPages` (chỉ runtime) |
| Cân nặng / BMI (header Cấp 1) | `giatri->>'VS_CANNANG'` của cột đầu tiên |
| Header cột: `31/03` + `07:00` | `cot.ngay` + `cot.gio` |
| `[3] Cấp III` | `ma_phancap` → `RenderGiaTri("PCCS", ma_phancap)` |

### 4.3 Bảng ma trận runtime

```csharp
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

    // Dòng "Ngày" + "Giờ"
    table.Rows.Add(BuildTimeRow("Ngày", cot, c => FmtDate(SafeDate(c.Ngay)), valueWidth, true));
    table.Rows.Add(BuildTimeRow("Giờ",  cot, c => c.Gio ?? "", valueWidth, true));

    // Dòng phân cấp CS (chỉ C23)
    if (string.Equals(_layout, "C23", StringComparison.OrdinalIgnoreCase))
        table.Rows.Add(BuildTimeRow("Phân cấp CS", cot,
            c => _resolver.RenderGiaTri("PCCS", c.MaPhancap), valueWidth, false));

    // Các dòng chỉ tiêu theo thứ tự metadata
    string nhomTruoc = null;
    foreach (var ct in _chiTieu)
    {
        var row = new XRTableRow();
        var tenNhom = _resolver.TenNhom(ct.Manhom);
        row.Cells.Add(BuildCell(tenNhom == nhomTruoc ? "" : tenNhom, LabelNhomWidth, true, false));
        var nhan = ct.Diengiai + (string.IsNullOrEmpty(ct.Donvi) ? "" : " (" + ct.Donvi + ")");
        row.Cells.Add(BuildCell(nhan, LabelChiTieuWidth, false, false));
        foreach (var c in cot)
            row.Cells.Add(BuildCell(_renderer.RenderCell(ct, c.Giatri), valueWidth, false, true));
        table.Rows.Add(row);
        nhomTruoc = tenNhom;
    }

    // Dòng mã hóa can thiệp
    var rowMh = new XRTableRow();
    rowMh.Cells.Add(BuildCell("Can thiệp (mã hóa)", LabelNhomWidth + LabelChiTieuWidth, true, false));
    foreach (var c in cot)
        rowMh.Cells.Add(BuildCell(_renderer.RenderMaHoaCot(c), valueWidth, false, true));
    table.Rows.Add(rowMh);

    // Dòng ký tên điều dưỡng
    var rowKy = new XRTableRow { HeightF = 40 };
    rowKy.Cells.Add(BuildCell("Điều dưỡng thực hiện", LabelNhomWidth + LabelChiTieuWidth, false, false));
    foreach (var c in cot)
    {
        var ten = !string.IsNullOrEmpty(c.TennvSnapshot)
            ? c.TennvSnapshot
            : _resolver.TenNhanVien(c.Manv);
        rowKy.Cells.Add(BuildCell(ten, valueWidth, false, true));
    }
    table.Rows.Add(rowKy);

    host.Controls.Add(table);
    return top + table.HeightF + 12f;
}
```

### 4.4 Width constants

```csharp
private const float LabelNhomWidth = 130f;      // cột nhãn nhóm
private const float LabelChiTieuWidth = 200f;   // cột nhãn chỉ tiêu
private const float MinValueWidth = 70f;        // cột giá trị tối thiểu

private float ComputeValueWidth(int soCot)
{
    if (soCot <= 0) return MinValueWidth;
    var avail = GetPageWidth() - LabelNhomWidth - LabelChiTieuWidth;
    var w = avail / soCot;
    return w < MinValueWidth ? MinValueWidth : w;
}

private float GetPageWidth()
{
    return 1100f;  // A4 ngang @96dpi trừ margin
}
```

### 4.5 Footer: nội dung mã hóa + chẩn đoán ĐD

```csharp
private float AddFooter(XRPanel host, ReportPageModel page, float top)
{
    // Khối "Nội dung mã hóa" — tự sinh từ mã đã dùng trong các cột của page
    var noiDungMaHoa = _renderer.RenderNoiDungMaHoa(page.Cot);
    if (!string.IsNullOrEmpty(noiDungMaHoa))
    {
        AddLabel(host, "Nội dung mã hóa:", 0, top, GetPageWidth(), 14, true, false, 8f);
        top += 14;
        var lbl = AddLabel(host, noiDungMaHoa, 0, top, GetPageWidth(), 14, false, false, 8f);
        lbl.CanGrow = true;
        lbl.Multiline = true;
        top += noiDungMaHoa.Split('\n').Length * 14f + 4f;
    }

    // Chẩn đoán điều dưỡng (từ header phiếu)
    if (_phieu.Chandoandd != null && _phieu.Chandoandd.Count > 0)
    {
        AddLabel(host, "Chẩn đoán điều dưỡng / Mục tiêu:", 0, top, GetPageWidth(), 14, true, false, 8f);
        top += 14;
        foreach (var item in _phieu.Chandoandd)
        {
            var text = "- " + (string)item["chandoan"] +
                (string.IsNullOrEmpty((string)item["muctieu"]) ? "" : "  →  Mục tiêu: " + (string)item["muctieu"]);
            AddLabel(host, text, 10, top, GetPageWidth() - 10, 14, false, false, 8f);
            top += 14f;
        }
    }
    return top + 10f;
}
```

---

## 5. Render giá trị

### 5.1 ReportValueRenderer — render 1 ô

```csharp
// Từ ReportValueRenderer.cs
public string RenderCell(ChiTieuModel ct, JObject giatri)
{
    if (ct == null || giatri == null) return string.Empty;
    var tok = giatri[ct.Maso];
    if (tok == null || tok.Type == JTokenType.Null) return string.Empty;

    if (ct.Kieunhap == "DM")
    {
        if (ct.ChonNhieu && tok.Type == JTokenType.Array)
            return string.Join(", ", ((JArray)tok).Select(x => _resolver.RenderGiaTri(ct.TypeDm, (string)x)));
        return _resolver.RenderGiaTri(ct.TypeDm, (string)tok);
    }
    return tok.ToString();
}
```

### 5.2 Quy tắc render theo kieunhap

| `kieunhap` | Input JSON | Output in |
|---|---|---|
| `SO` | `134` | `134` |
| `TEXT` | `"90/50"` | `90/50` |
| `MEMO` | `"bé tỉnh môi hồng..."` | `bé tỉnh môi hồng...` (wrap) |
| `DM` (đơn) | `"HONG"` | `Hồng` (join `cs_dm_giatri`) |
| `DM` (nhiều) | `["CHAO","SUA"]` | `Cháo, sữa` |
| `DM_TEXT` | `{"ma":"BT","txt":null}` | `Bình thường` |
| `DM_TEXT` | `{"ma":null,"txt":"Canula 1 l/p"}` | `Canula 1 l/p` |
| `BOOL` | `true` | `x` |
| `TINH` | `16.62` | `16.62` |

> Mã không tìm thấy: in `[MÃ LỖI: XXX]`, ghi warning log, không im lặng bỏ mất dữ liệu.

### 5.3 Render khối "Nội dung mã hóa" — tự sinh

```csharp
// Từ ReportValueRenderer.cs
public string RenderNoiDungMaHoa(IEnumerable<CsCotThoiDiemModel> cot)
{
    var used = new Dictionary<string, HashSet<string>>();
    foreach (var c in cot)
    {
        if (c.Mahoa == null) continue;
        foreach (var prop in c.Mahoa.Properties())
        {
            var nhom = prop.Name;
            if (!used.ContainsKey(nhom)) used[nhom] = new HashSet<string>();
            if (prop.Value.Type == JTokenType.Array)
                foreach (var v in (JArray)prop.Value)
                    used[nhom].Add((string)v);
        }
    }

    var lines = new List<string>();
    foreach (var kv in used)
    {
        var items = kv.Value
            .OrderBy(x => x)
            .Select(ma => ma + "=" + _resolver.RenderMaHoa(kv.Key, ma));
        lines.Add(kv.Key + ": " + string.Join(", ", items));
    }
    return string.Join("\n", lines);
}
```

**Input:**
```json
{
  "T": ["1"],
  "C": ["C2", "C3"],
  "TV": ["4", {"txt":"hướng dẫn người nhà lau mát cho bé"}]
}
```

**Output:**
```
T: 1=Thực hiện y lệnh thuốc uống
C: C2=Đo dấu hiệu sinh tồn, C3=Báo BS khám
TV: 4=NB, người nhà phối hợp NVYT theo dõi...
```

### 5.4 Render mã hóa 1 cột

```csharp
public string RenderMaHoaCot(CsCotThoiDiemModel cot)
{
    if (cot.Mahoa == null) return string.Empty;
    var parts = new List<string>();
    foreach (var prop in cot.Mahoa.Properties())
    {
        if (prop.Value.Type == JTokenType.Array)
        {
            var codes = ((JArray)prop.Value).Select(x => (string)x);
            parts.Add(prop.Name + ":" + string.Join(",", codes));
        }
    }
    return string.Join(" | ", parts);
}
```

**Output:** `T:1 | C:C2,C3,C7,C13,C121 | TV:1,2,3,4,5,6,7,8,9,10,11`

---

## 6. Layout Cấp 1 và Cấp 2-3

### 6.1 Layout Cấp 2-3 (`layout = "C23"`)

```
A4 landscape
┌──────────────────────────────────────────────┬──────────┐
│ header bệnh nhân                             │ thông tin│
├─────────┬──────────────┬────┬────┬────┬──────┤ chẩn đoán│
│ nhóm    │ chỉ tiêu     │ C1 │ C2 │ C3 │ C4   │ ĐD/mã hóa│
│         │              │    │    │    │      │ ghi chú  │
├─────────┴──────────────┴────┴────┴────┴──────┤          │
│ can thiệp / nội dung mã hóa / ký tên         │          │
└──────────────────────────────────────────────┴──────────┘
```

**Khác biệt C23:**
- Có dòng "Phân cấp CS" (`ma_phancap` → `[3] Cấp III`).
- Mỗi cột có Ngày riêng (header 2 dòng: `31/03` + `07:00`).
- Cân nặng/BMI nằm trong khối chỉ tiêu theo cột (không ở header).
- Khối chẩn đoán ĐD/mục tiêu + ghi chú + nội dung mã hóa nằm ở **cột phải**.

### 6.2 Layout Cấp 1 (`layout = "C1"`)

```
A4 landscape
┌────────────── header bệnh nhân / ngày chăm sóc ──────────────┐
├─────────┬──────────────┬────┬────┬────┬────┬────┬────┬────┬────┤
│ nhóm    │ chỉ tiêu     │ C1 │ C2 │ C3 │ C4 │ C5 │ C6 │ C7 │ C9 │
├─────────┴──────────────┴────┴────┴────┴────┴────┴────┴────┴────┤
│ can thiệp / nội dung mã hóa / ký tên                           │
└──────────────────────────────────────────────────────────────────┘
```

**Khác biệt C1:**
- Không có dòng "Phân cấp CS".
- Cân nặng/BMI ở header (lấy giá trị cột đầu tiên).
- Tối đa 9 cột/tờ (`socot_in = 9`).
- Có: thở máy, CVP, IBP, dịch vào/dịch ra, dẫn lưu/HMNT, vết thương/loét chi tiết.
- Khối "Nội dung mã hóa" nằm ở cuối trang (không có cột phải).

### 6.3 Thông số layout đã chốt

| Thông số | Giá trị |
|---|---|
| Khổ giấy | A4 ngang (Landscape) |
| Margin | 40px (~15mm trái/phải, 10mm trên/dưới) |
| Font | Times New Roman 8pt (nhãn bold 8pt, giá trị 8pt) |
| Nhãn nhóm | 130px |
| Nhãn chỉ tiêu | 200px |
| Cột giá trị | chia đều phần còn lại, tối thiểu 70px |
| Cấp 1 | tối đa 9 cột/tờ |
| Cấp 2-3 | tối đa 4 cột/tờ |
| Border | `BorderSide.All`, 1px đen |
| `WordWrap` | true trên mọi ô giá trị |
| `CanGrow` | true cho MEMO và footer |

### 6.4 Phân tờ

Nếu số cột > `socot_in`, `ReportPagingService` tách thành nhiều tờ:
- Cùng header lặp mỗi tờ.
- `RuntimePageNumber` tăng dần.
- Khối "Nội dung mã hóa" chỉ in **các mã xuất hiện trong tờ đó** (đúng như PDF gốc: tờ 2 và tờ 3 có khối mã hóa khác nhau).

---

## 7. Chữ ký và nhân viên

| Quy tắc | Chi tiết |
|---|---|
| **Chỉ in `manv` và `tennv_snapshot`** | Đã lưu snapshot tên lúc nhập |
| **Fallback** | Nếu snapshot rỗng, fallback tra `dmnhanvien` qua `ICatalogResolver.TenNhanVien(manv)` |
| **Học hàm** | `hocham + holot + ten` (VD: `CN ĐD Nguyễn Dương Hồng Như`) |
| **Không load ảnh chữ ký** | Trong scope này, chỉ lưu `manv` + tên snapshot |
| **Ký số** | Quy trình riêng, nhận chữ ký từ module ngoài theo `idchamsoc` + page runtime |

```csharp
// Từ rptDynamicCare.cs — dòng ký tên
var ten = !string.IsNullOrEmpty(c.TennvSnapshot)
    ? c.TennvSnapshot
    : (_resolver != null ? _resolver.TenNhanVien(c.Manv) : c.Manv);
rowKy.Cells.Add(BuildCell(ten, valueWidth, false, true));
```

---

## 8. Preview, print và PDF

### 8.1 Preview

```csharp
using (var tool = new ReportPrintTool(report))
{
    tool.ShowPreviewDialog();
}
```

### 8.2 In

- Cho người dùng chọn printer nếu DevExpress hỗ trợ.
- In tất cả runtime pages theo đúng thứ tự.
- Không in các page rỗng.
- Trước khi in, ghi `PRINT_CLICK`.
- Sau khi thành công ghi `PRINT_SUCCESS`; lỗi ghi `PRINT_ERROR`.

### 8.3 PDF

**Tên file:**
```
PCS_{maba}_{maloai}_{yyyyMMdd}_{timestamp}.pdf
```

Không đưa số tờ vào tên file vì một file có thể có nhiều runtime page.

**Trước export:**
- Tạo thư mục nếu chưa có.
- Kiểm tra file đang bị khóa.
- Hỏi overwrite nếu tồn tại.
- Ghi log đường dẫn.

```csharp
// Từ frmDemoPhieuChamSoc.cs
var pdfName = string.Format("report_{0}_{1}_{2:yyyyMMdd_HHmmss}.pdf",
    _phieu.Maloai, _phieu.Idchamsoc, DateTime.Now);
var pdfPath = Path.Combine(outputFolder, pdfName);
report.ExportToPdf(pdfPath);
```

---

## 9. Test report độc lập từ JSON

### 9.1 File JSON mẫu

```
DemoData/Phieu/
├── cs_phieuchamsoc_1001.jsonc     ← Cấp 2-3, 4 cột (Linh Đan)
├── cs_phieuchamsoc_1002.jsonc     ← Cấp 1, 9 cột (Dương Trọng Phú)
└── cs_phieuchamsoc_10columns.jsonc ← 10 cột cùng ngày, test paging
```

### 9.2 File Cấp 2-3 phải chứa

- BN `63408`, MABA `010307/26`, chẩn đoán J06.9.
- 4 cột 07:00, 10:00, 13:00, 19:00.
- Mã hóa T/C/TV.
- Chẩn đoán ĐD `HH`.

### 9.3 File 10 cột phải chứa

- 10 cột cùng ngày (`07:00` → `16:00`).
- Cấu hình `socot_in = 4`.
- Expected: 3 runtime pages [4, 4, 2].

### 9.4 Test từ JSON không cần DB

```csharp
// Nạp JSON file
var phieu = _phieuFile.Open(path);   // PhieuFileService.Open

// Lấy cấu hình loại phiếu
var loai = _ctx.GetLoaiPhieu(phieu.Maloai);  // cs_dm_giatri[type=LOAIPHIEU]

// Dựng report
var report = new rptDynamicCare(
    phieu, _ctx.GetChiTieuApDung(phieu.Maloai), _ctx,
    loai.Layout, loai.Diengiai, loai.Ms, loai.SocotIn);
report.CreateDocument();

// Kiểm tra số trang runtime
var pages = report.Pages.Count;  // 10 cột / 4 cột per tờ = 3 pages
```

---

## 10. Áp vào hệ thống hiện tại

### 10.1 Phần đã sẵn sàng

| Thành phần | File | Sẵn sàng? |
|---|---|---|
| Report runtime | `rptDynamicCare.cs` | ✅ Dựng `XRTable` runtime, header + matrix + footer |
| Paging | `ReportPagingService.cs` | ✅ Tách theo ngày + `socot_in` |
| Value renderer | `ReportValueRenderer.cs` | ✅ Mã → diễn giải, khối mã hóa |
| Catalog resolver | `ICatalogResolver` + `DemoDataContext` | ✅ Render mã, tên nhóm, tên nhân viên |
| JSON loader | `PhieuFileService.cs` | ✅ Mở file JSONC, round-trip |
| Preview + PDF | `frmDemoPhieuChamSoc.cs` | ✅ `ReportPrintTool.ShowPreviewDialog()` + `ExportToPdf()` |

### 10.2 Phần cần bổ sung khi ráp hệ thống thật

| Thành phần | Lý do |
|---|---|
| `rptPhieuChamSocC1` riêng | Tách layout C1 (cột phải không có, 9 cột, header có cân nặng) |
| `rptPhieuChamSocC23` riêng | Tách layout C23 (cột phải có chẩn đoán ĐD, 4 cột) |
| `ReportJsonLoader` | Validate JSON trước khi dựng report, báo path lỗi cụ thể |
| `frmPhieuPrintSelect` | Form chọn in: chọn BN/đợt → chọn phiếu → chọn cột → preview |
| Nguồn database | Gọi `cs_get_phieuchamsoc(id)` thay vì đọc file |
| Merge nhóm dọc | `MergeVertical` cho cột nhãn nhóm (cha/con) |
| Expression index | Thống kê chỉ tiêu số hay dùng (nhiệt độ, mạch) |

### 10.3 Test case bắt buộc

**Data loading:**
- [ ] Load JSON hợp lệ.
- [ ] JSON thiếu `phieu` báo lỗi rõ.
- [ ] JSON thiếu `cauhinh.socot_in` báo lỗi rõ.
- [ ] JSON Unicode không lỗi.
- [ ] Load từ DB và file cho cùng kết quả model.

**Paging:**
- [ ] 4 cột, cấu hình 4 → 1 page.
- [ ] 10 cột, cấu hình 4 → 3 page.
- [ ] 0 cột → báo không có dữ liệu để in.
- [ ] Cột rỗng vẫn được tính.
- [ ] Hai ngày không trộn page.
- [ ] Cột không đúng thứ tự được sort lại.
- [ ] Chọn subset cột chỉ ảnh hưởng report.

**Rendering:**
- [ ] Số hiển thị đúng.
- [ ] Danh mục hiển thị diễn giải.
- [ ] Danh mục nhiều lựa chọn hiển thị nối bằng dấu phẩy.
- [ ] `DM_TEXT` hiển thị mã hoặc text.
- [ ] Memo wrap không làm mất chữ.
- [ ] Mã hóa hiển thị đúng nhóm và thứ tự.
- [ ] Nhân viên hiển thị đúng snapshot.
- [ ] Cấp 1 dựng đủ các nhóm.
- [ ] Cấp 2-3 có panel phải.

**Output:**
- [ ] Preview không crash.
- [ ] Export PDF mở được.
- [ ] Số page PDF đúng số runtime page.
- [ ] 10 cột / 4 cột in cho đúng 3 tờ.
- [ ] Không lưu `toso`.
- [ ] File JSON có thể in lại khi database tắt.
- [ ] Log có preview/print/export success hoặc error.
