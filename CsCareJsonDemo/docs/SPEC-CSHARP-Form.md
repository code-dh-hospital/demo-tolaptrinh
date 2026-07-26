# SPEC-CSHARP-Form — Thông số kỹ thuật Form nhập liệu WinForms

> **Stack:** WinForms .NET Framework 4.5 · C# 5/6 · DevExpress 17.1 · Npgsql 2.2.3 · Newtonsoft.Json 13.0.3  
> **Nguồn sự thật:** `docs/Plan/PLAN.md` (PLAN v3 + TECH-01) + codebase hiện tại  
> **Mục tiêu:** Nhìn vào tài liệu này có thể áp vào hệ thống hiện tại

---

## Mục lục

1. [Điểm mấu chốt từ codebase hiện tại](#1-điểm-mấu-chốt-từ-codebase-hiện-tại)
2. [Kiến trúc form và luồng xử lý](#2-kiến-trúc-form-và-luồng-xử-lý)
3. [Form danh sách — frmPhieuChamSocList](#3-form-danh-sách--frmphieuchamsoclist)
4. [Form nhập — frmPhieuChamSocEdit](#4-form-nhập--frmphieuchamsocedit)
5. [Grid động — DynamicGridBuilder](#5-grid-động--dynamicgridbuilder)
6. [Editor factory](#6-editor-factory)
7. [Build JSON payload](#7-build-json-payload)
8. [Validate client](#8-validate-client)
9. [Log](#9-log)

---

## 1. Điểm mấu chốt từ codebase hiện tại

### 1.1 Solution structure (đã có)

```
CsCareJsonDemo.sln
├── src/
│   ├── CsCareJsonDemo.Domain/          ← logic thuần, không phụ thuộc DevExpress
│   │   ├── Models/
│   │   │   ├── ConfigModels.cs         ← NhomModel, ChiTieuModel, GiaTriModel, MaHoaModel, LoaiPhieuInfo
│   │   │   ├── PhieuChamSocModel.cs    ← CsPhieuChamSocModel, CsCotThoiDiemModel, DateUtil
│   │   │   └── TableModels.cs          ← BenhNhanModel, QtDieuTriModel, NhanVienModel
│   │   ├── Json/
│   │   │   └── JsoncDocument.cs        ← StripComments (bỏ // và /* */ trước deserialize)
│   │   └── Services/
│   │       ├── MaHoaParser.cs          ← Parse "T:1,6; C:C2,C3" <-> JObject
│   │       ├── PhieuValidator.cs       ← Validate thuần (không DevExpress)
│   │       └── ValueTokenMapper.cs     ← Chuyển cell value -> JToken theo kieunhap
│   │
│   ├── CsCareJsonDemo.WinForms/        ← UI, phụ thuộc DevExpress 17.1
│   │   ├── Forms/
│   │   │   ├── frmDemoPhieuChamSoc.cs  ← Form duy nhất demo (nạp JSONC, grid động, lưu, in)
│   │   │   ├── frmColumnInfo.cs        ← Popup thêm/sửa cột thời điểm
│   │   │   └── *.Designer.cs
│   │   ├── Editors/
│   │   │   └── DemoEditorFactory.cs    ← Cache RepositoryItem theo maso
│   │   └── Services/
│   │       ├── DemoDataContext.cs      ← Nạp JSONC, implement ICatalogResolver + IGiaTriCatalog
│   │       ├── DynamicGridBuilder.cs   ← Dựng DataTable pivot + bind GridView
│   │       ├── GridPayloadMapper.cs    ← Gom grid -> CsPhieuChamSocModel
│   │       ├── JsoncFileService.cs    ← Read/Write JSONC
│   │       └── PhieuFileService.cs     ← Mở/lưu file phiếu
│   │
│   └── CsCareJsonDemo.Reports/         ← Report động, phụ thuộc DevExpress.XtraReports
│       ├── Reports/
│       │   └── rptDynamicCare.cs       ← XtraReport dựng runtime
│       └── Services/
│           ├── ReportPagingService.cs  ← Tự tách tờ theo ngày + socot_in
│           └── ReportValueRenderer.cs  ← Render mã -> diễn giải
```

### 1.2 Nguyên tắc kiến trúc đã chốt

| Nguyên tắc | Chi tiết |
|---|---|
| **Metadata-driven** | Dòng grid sinh từ `cs_dm_chitieu` + `apdung ? maloai`. Không hard-code dòng phiếu. |
| **1 cửa ghi** | Toàn bộ phiếu → 1 JSONB → `cs_luu_phieuchamsoc()`. Không INSERT/UPDATE rời rạc từ client. |
| **Logic thuần tách riêng** | `Domain` không phụ thuộc DevExpress. `ValueTokenMapper`, `PhieuValidator`, `MaHoaParser` test được độc lập. |
| **Cache editor** | `DemoEditorFactory` tạo 1 `RepositoryItem` cho mỗi `maso`, không tạo lại mỗi lần scroll. |
| **Không lưu `toso`** | Số tờ chỉ tính runtime trong report. |
| **Snapshot tên nhân viên** | `tennv_snapshot` chốt tên lúc ký, tránh đổi tên về sau. |
| **Ô rỗng không lưu key** | EAV jsonb chỉ lưu ô có giá trị. |

### 1.3 DTO hiện tại (C# 5/6 — không auto-property initializer)

**`CsPhieuChamSocModel` (header + cot[]):**

```csharp
public class CsPhieuChamSocModel
{
    [JsonProperty("idchamsoc")] public long Idchamsoc { get; set; }
    [JsonProperty("maloai")] public string Maloai { get; set; }
    [JsonProperty("mabn")] public string Mabn { get; set; }
    [JsonProperty("makb")] public string Makb { get; set; }
    [JsonProperty("maba")] public string Maba { get; set; }
    [JsonProperty("iddienbien")] public long Iddienbien { get; set; }
    [JsonProperty("ngaychamsoc")] public string Ngaychamsoc { get; set; } // yyyy-MM-dd
    [JsonProperty("hanhchinh")] public JObject Hanhchinh { get; set; }
    [JsonProperty("thongtinchung")] public JObject Thongtinchung { get; set; }
    [JsonProperty("chandoandd")] public JArray Chandoandd { get; set; }
    [JsonProperty("xoa")] public int Xoa { get; set; }
    [JsonProperty("trangthai")] public int Trangthai { get; set; } // 0 nháp, 1 đã lưu, 2 đã ký, 3 đã khóa
    [JsonProperty("cot")] public List<CsCotThoiDiemModel> Cot { get; set; }
}
```

**`CsCotThoiDiemModel` (1 cột thời điểm):**

```csharp
public class CsCotThoiDiemModel
{
    [JsonProperty("thutu")] public short Thutu { get; set; }
    [JsonProperty("ngay")] public string Ngay { get; set; }   // yyyy-MM-dd
    [JsonProperty("gio")] public string Gio { get; set; }    // HH:mm
    [JsonProperty("manv")] public string Manv { get; set; }
    [JsonProperty("tennv_snapshot")] public string TennvSnapshot { get; set; }
    [JsonProperty("ma_phancap")] public string MaPhancap { get; set; }
    [JsonProperty("giatri")] public JObject Giatri { get; set; }   // { maso: value }
    [JsonProperty("mahoa")] public JObject Mahoa { get; set; }      // { nhom: [ma] }
}
```

**`ChiTieuModel` (metadata 1 dòng):**

```csharp
public class ChiTieuModel
{
    [JsonProperty("maso")] public string Maso { get; set; }
    [JsonProperty("manhom")] public string Manhom { get; set; }
    [JsonProperty("diengiai")] public string Diengiai { get; set; }
    [JsonProperty("kieunhap")] public string Kieunhap { get; set; } // SO|TEXT|MEMO|DM|TINH
    [JsonProperty("type_dm")] public string TypeDm { get; set; }
    [JsonProperty("chon_nhieu")] public bool ChonNhieu { get; set; }
    [JsonProperty("donvi")] public string Donvi { get; set; }
    [JsonProperty("apdung")] public Dictionary<string, int> Apdung { get; set; }
    [JsonProperty("gt_min")] public double? GtMin { get; set; }
    [JsonProperty("gt_max")] public double? GtMax { get; set; }
}
```

---

## 2. Kiến trúc form và luồng xử lý

### 2.1 Luồng tổng thể

```
[DevExpress WinForm]
  ├─ Nạp danh mục:   DemoDataContext.LoadAll(tablesFolder)
  │                   → cs_dm_nhom, cs_dm_chitieu, cs_dm_giatri, cs_dm_mahoa
  │                   → dmbenhnhan, qtdieutri, dmnhanvien
  ├─ Chọn BN:        dmbenhnhan / qtdieutri (mabn, makb, maba, iddienbien)
  ├─ Tạo/mở phiếu:   PhieuFileService.Open(path) hoặc new CsPhieuChamSocModel
  ├─ Nhập ma trận:   dòng = chỉ tiêu, cột = thời điểm (ngày+giờ)
  ├─ LƯU:            GridPayloadMapper → CsPhieuChamSocModel → JSON → file/DB
  ├─ TÌM:            (demo: mở file; hệ thống thật: cs_ds_phieuchamsoc)
  ├─ MỞ:             LoadFile → RebuildGrid
  └─ IN:             rptDynamicCare → ReportPagingService → XtraReport runtime
```

### 2.2 Thứ tự gọi database / nạp dữ liệu

**Quy tắc cứng:** Không gọi database trong `CustomRowCellEdit`, `CellValueChanged` hoặc vòng lặp dựng grid. Metadata phải được nạp một lần rồi cache trong form.

```csharp
// Code thực tế từ frmDemoPhieuChamSoc.cs
private void TryLoadTables(string tablesFolder)
{
    _ctx = new DemoDataContext(_jsonc);
    _ctx.LoadAll(tablesFolder);                    // nạp 1 lần
    _editorFactory = new DemoEditorFactory();       // cache editor
    _gridBuilder = new DynamicGridBuilder(_ctx, _editorFactory);
    _mapper = new GridPayloadMapper(_ctx);          // build payload
}
```

### 2.3 Cache cấu hình

Cache theo key `maloai` trong thời gian sống của form. Khi danh mục thay đổi, phải rebuild grid:

```csharp
// Lọc chỉ tiêu áp dụng cho loại phiếu, sắp theo thứ tự apdung[maloai]
public List<ChiTieuModel> GetChiTieuApDung(string maloai)
{
    return ChiTieu
        .Where(c => c.Xoa == 0 && c.Apdung != null && c.Apdung.ContainsKey(maloai))
        .OrderBy(c => c.Apdung[maloai])
        .ToList();
}
```

---

## 3. Form danh sách — frmPhieuChamSocList

> **Trạng thái codebase:** Demo hiện tại dùng 1 form duy nhất (`frmDemoPhieuChamSoc`). Khi ráp hệ thống thật, tách thành `frmPhieuChamSocList` + `frmPhieuChamSocEdit`.

### 3.1 Bố cục

```
┌ Bộ lọc ──────────────────────────────────────────────────┐
│ mabn | makb | maba | iddienbien | loại phiếu | từ ngày | đến ngày │
├ Danh sách phiếu (GridControl) ────────────────────────────┤
│ Ngày | Loại phiếu | MS | Tờ số | Số cột | Giờ đầu-cuối | Khoa | Phòng/Giường | Trạng thái | Người tạo │
├ Thao tác ─────────────────────────────────────────────────┤
│ Thêm phiếu | Sửa | Xem/In | Nhân bản | Xóa mềm | Khóa | Xem JSON │
└──────────────────────────────────────────────────────────┘
```

### 3.2 Luồng xử lý

1. Nhập `mabn` → nạp `qtdieutri` để chọn đợt điều trị (`makb`, `maba`, `iddienbien`).
2. Gọi `cs_ds_phieuchamsoc(mabn, makb, maba, iddienbien, tungay, denngay, maloai)`.
3. Hiện `GridControl` danh sách.
4. `RowStyle`: phiếu `trangthai = 3` (đã khóa) tô xám, không cho double-click sửa, chỉ xem/in.
5. Nút **Nhân bản sang ngày mới**: copy nguyên phiếu, chỉ đổi `ngaychamsoc`.

---

## 4. Form nhập — frmPhieuChamSocEdit

### 4.1 Bố cục

```
[Header bệnh nhân và đợt điều trị — readonly từ hanhchinh jsonb]
[Thông tin chung phiếu: ngày chăm sóc, dị ứng, ghi chú ĐD, bàn giao]
[Thanh công cụ cột thời điểm: + Thêm | Copy cột trước | Sửa cột | Xóa cột]
[Grid động: dòng = chỉ tiêu, cột = thời điểm]
[Tab: Chẩn đoán ĐD/Mục tiêu | Ghi chú điều dưỡng | Nội dung mã hóa (xem trước)]
[ Nút Lưu ] [ Lưu và khóa ] [ Xem trước ] [ Đóng ]
```

### 4.2 Vùng header

Đọc từ `hanhchinh` jsonb (snapshot), không join database:
- `tenbn`, `ngaysinh`, `gioitinh` (từ `dmbenhnhan`)
- `tenkhoa`, `phong`, `giuong` (từ `qtdieutri`)
- `chandoan` (từ `qtdieutri`)
- `ms` (từ `cs_dm_giatri[type=LOAIPHIEU].thuoctinh.ms`)

### 4.3 Ma trận nhập liệu (phần cốt lõi)

**Cách làm (đã implement trong `DynamicGridBuilder.cs`):** Dùng `GridControl` với `DataTable` pivot.

```
DataTable cấu trúc:
  __maso    (string, hidden)         ← key jsonb
  __nhom    (string, visible/group)  ← "Hô hấp / Thở oxy"
  __chitieu (string, fixed left)     ← "Mạch (lần/phút)"
  __donvi   (string, hidden)
  C1, C2... Cn (string — 1 cột / thời điểm)
```

**Gán editor theo kiểu dữ liệu của DÒNG, không theo cột:**

```csharp
// Từ frmDemoPhieuChamSoc.cs — GridView_CustomRowCellEdit
private void GridView_CustomRowCellEdit(object sender, CustomRowCellEditEventArgs e)
{
    var editor = _gridBuilder.ResolveEditor(gridView, e.RowHandle, e.Column);
    if (editor != null)
    {
        e.RepositoryItem = editor;
    }
}

// Từ DynamicGridBuilder.cs — ResolveEditor
public RepositoryItem ResolveEditor(GridView view, int rowHandle, GridColumn column)
{
    if (column == null || IsFixed(column.FieldName)) return null;

    var maso = Convert.ToString(view.GetRowCellValue(rowHandle, ColMaso));
    ChiTieuModel ct;
    if (!_chiTieuByMaso.TryGetValue(maso, out ct)) return null;

    var giaTri = ct.Kieunhap == "DM"
        ? _ctx.GetGiaTriTheoType(ct.TypeDm)
        : new List<GiaTriModel>();
    return _editors.GetEditor(ct, giaTri);
}
```

### 4.4 Cấu hình GridView

| Cấu hình | Giá trị | Lý do |
|---|---|---|
| `OptionsView.ShowGroupPanel` | `false` | Không cho kéo cột ra group panel |
| `OptionsBehavior.Editable` | `true` | Cho phép nhập |
| `OptionsSelection.MultiSelect` | `true` | Copy/paste khối ô kiểu Excel |
| `MultiSelectMode` | `CellSelect` | Chọn ô, không chọn dòng |
| `TENDONG` | `Fixed = FixedStyle.Left`, `AllowEdit = false` | Nhãn dòng cố định, không sửa |
| `OptionsView.RowAutoHeight` | `true` (nếu có MEMO) | Dòng MEMO cao hơn |
| Header cột | 2 dòng: `dd/MM` + `HH:mm` | Dùng `ColCaption` |

```csharp
// Từ DynamicGridBuilder.cs
public static string ColCaption(int index, CsCotThoiDiemModel cot)
{
    var gio = string.IsNullOrEmpty(cot.Gio) ? "" : cot.Gio;
    var ngay = cot.NgayDate().ToString("dd/MM");
    return string.Format("C{0} - {1} ({2})", index + 1, gio, ngay);
}
```

### 4.5 Toolbar cột thời điểm

| Nút | Hành vi | Code tham chiếu |
|---|---|---|
| **+ Thêm cột** | Popup `frmColumnInfo`: nhập Ngày + Giờ + Phân cấp CS + Điều dưỡng. Chặn nếu vượt `socot_in * 5` (demo). | `btnThemCot_Click` |
| **Copy cột trước** | Clone toàn bộ `giatri` + `mahoa` cột n-1, chỉ đổi giờ. **Tính năng dùng nhiều nhất (~80% thao tác thực tế).** | `btnCopyCot_Click` |
| **Xóa cột** | Confirm, xóa trong model. Đánh lại `thutu` liên tục. | `btnXoaCot_Click` |
| **Sửa thông tin cột** | Đổi ngày/giờ/điều dưỡng ký qua `frmColumnInfo`. | `btnSuaCot_Click` |

**Copy cột trước — code thực tế:**

```csharp
private void btnCopyCot_Click(object sender, EventArgs e)
{
    FlushGridToModel();
    var prev = _phieu.Cot[_phieu.Cot.Count - 1];
    var clone = new CsCotThoiDiemModel
    {
        Thutu = (short)(_phieu.Cot.Count + 1),
        Ngay = prev.Ngay,
        Gio = prev.Gio,
        MaPhancap = prev.MaPhancap,
        Manv = prev.Manv,
        TennvSnapshot = prev.TennvSnapshot,
        // DeepClone giatri + mahoa
        Giatri = prev.Giatri != null ? (JObject)prev.Giatri.DeepClone() : new JObject(),
        Mahoa = prev.Mahoa != null ? (JObject)prev.Mahoa.DeepClone() : new JObject()
    };
    _phieu.Cot.Add(clone);
    RebuildGrid();
}
```

### 4.6 Vùng dưới (tab)

1. **Chẩn đoán ĐD / Mục tiêu** — `GridControl` editable, chọn mã từ `cs_dm_giatri[type=CHANDOANDD]`, tự đổ `muctieu_goiy`.
2. **Ghi chú điều dưỡng** — `MemoEdit` (lưu vào `thongtinchung.ghichu_dd`).
3. **Nội dung mã hóa (xem trước)** — readonly, render từ mã đang chọn.

---

## 5. Grid động — DynamicGridBuilder

### 5.1 Build DataTable

```csharp
// Từ DynamicGridBuilder.cs
public DataTable Build(GridView view, CsPhieuChamSocModel phieu)
{
    _rows = _ctx.GetChiTieuApDung(phieu.Maloai);   // lọc + sắp theo apdung

    var table = new DataTable("phieu");
    table.Columns.Add(ColMaso, typeof(string));     // "__maso"
    table.Columns.Add(ColNhom, typeof(string));      // "__nhom"
    table.Columns.Add(ColChiTieu, typeof(string));   // "__chitieu"
    table.Columns.Add(ColDonVi, typeof(string));    // "__donvi"

    for (var i = 0; i < phieu.Cot.Count; i++)
        table.Columns.Add(ColName(i), typeof(string));  // "C1", "C2"...

    foreach (var ct in _rows)
    {
        _chiTieuByMaso[ct.Maso] = ct;
        var row = table.NewRow();
        row[ColMaso] = ct.Maso;
        row[ColNhom] = _ctx.GetTenNhomDayDu(ct.Manhom);
        row[ColChiTieu] = ct.Diengiai + (string.IsNullOrEmpty(ct.Donvi) ? "" : " (" + ct.Donvi + ")");
        for (var i = 0; i < phieu.Cot.Count; i++)
            row[ColName(i)] = CellDisplay(ct, phieu.Cot[i]);  // render mã -> diễn giải
        table.Rows.Add(row);
    }

    BindColumns(view, phieu);
    return table;
}
```

### 5.2 Hiển thị ô (mã → diễn giải)

```csharp
private string CellDisplay(ChiTieuModel ct, CsCotThoiDiemModel cot)
{
    JToken tok = cot.Giatri != null ? cot.Giatri[ct.Maso] : null;
    if (tok == null || tok.Type == JTokenType.Null) return string.Empty;

    if (ct.Kieunhap == "DM")
    {
        if (ct.ChonNhieu && tok.Type == JTokenType.Array)
            return string.Join(", ", ((JArray)tok).Select(x => _ctx.RenderGiaTri(ct.TypeDm, (string)x)));
        return _ctx.RenderGiaTri(ct.TypeDm, (string)tok);
    }
    return tok.ToString();
}
```

---

## 6. Editor factory

### 6.1 Cache RepositoryItem theo maso

```csharp
// Từ DemoEditorFactory.cs
public RepositoryItem GetEditor(ChiTieuModel ct, IList<GiaTriModel> giaTriTheoType)
{
    RepositoryItem cached;
    if (_cache.TryGetValue(ct.Maso, out cached)) return cached;

    RepositoryItem item;
    switch (ct.Kieunhap)
    {
        case "SO":    item = BuildSpin(ct);    break;
        case "MEMO":  item = BuildMemo();      break;
        case "DM":    item = ct.ChonNhieu ? BuildCheckedCombo(giaTriTheoType) : BuildLookup(giaTriTheoType); break;
        case "TINH":  item = BuildReadonly();   break;
        default:      item = new RepositoryItemTextEdit(); break;  // TEXT + fallback
    }

    _cache[ct.Maso] = item;
    return item;
}
```

### 6.2 Bảng editor theo kieunhap

| `kieunhap` | Editor | Cấu hình | Lưu trong jsonb |
|---|---|---|---|
| `SO` | `RepositoryItemSpinEdit` | `MinValue = gt_min`, `MaxValue = gt_max`, `IsFloatValue = true` | number |
| `TEXT` | `RepositoryItemTextEdit` | mặc định | string |
| `MEMO` | `RepositoryItemMemoExEdit` | popup toàn màn hình | string |
| `DM` (đơn) | `RepositoryItemLookUpEdit` | `ValueMember="Maso"`, `DisplayMember="Diengiai"` | mã string |
| `DM` (nhiều) | `RepositoryItemCheckedComboBoxEdit` | `SeparatorChar=','`, `Items.Add(maso, diengiai)` | array mã |
| `BOOL` | `RepositoryItemCheckEdit` | mặc định | boolean |
| `TINH` | `RepositoryItemTextEdit` | `ReadOnly = true` | number (tính lại) |

> **Lưu ý:** `DM_TEXT` (combo + text tự do) chưa implement trong codebase hiện tại. Khi áp vào hệ thống thật cần bổ sung `RepositoryItemComboBoxEdit` với `TextEditStyle = Standard`.

---

## 7. Build JSON payload

### 7.1 Gom grid → model

```csharp
// Từ GridPayloadMapper.cs
public CsPhieuChamSocModel BuildModel(CsPhieuChamSocModel current, GridView view, IList<ChiTieuModel> rows)
{
    for (var colIndex = 0; colIndex < current.Cot.Count; colIndex++)
    {
        var cot = current.Cot[colIndex];
        var giatri = new JObject();
        var field = DynamicGridBuilder.ColName(colIndex);  // "C1", "C2"...

        for (var r = 0; r < view.RowCount; r++)
        {
            var maso = Convert.ToString(view.GetRowCellValue(r, DynamicGridBuilder.ColMaso));
            ChiTieuModel ct = FindChiTieu(rows, maso);
            if (ct == null) continue;

            var raw = view.GetRowCellValue(r, field);
            var token = _tokenMapper.ToToken(ct, raw);  // ủy quyền cho ValueTokenMapper
            if (token != null)
                giatri[ct.Maso] = token;
        }
        cot.Giatri = giatri;
    }
    return current;
}
```

### 7.2 ValueTokenMapper — chuyển giá trị ô → JToken

```csharp
// Từ ValueTokenMapper.cs (Domain, thuần, test được)
public JToken ToToken(ChiTieuModel ct, object raw)
{
    if (ct == null || raw == null) return null;
    var s = Convert.ToString(raw);
    if (string.IsNullOrEmpty(s) || s.Trim().Length == 0) return null;  // ô rỗng bỏ key

    switch (ct.Kieunhap)
    {
        case "SO":
            double num;
            if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out num))
                return new JValue(num);
            return new JValue(s);  // fallback
        case "DM":
            if (ct.ChonNhieu)
            {
                var parts = s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                             .Select(p => p.Trim())
                             .Select(p => ToMa(ct.TypeDm, p));  // diễn giải -> mã
                return parts.Count() == 0 ? null : new JArray(parts);
            }
            return new JValue(ToMa(ct.TypeDm, s.Trim()));
        case "TINH":
            return null;  // readonly, tính lại
        default:  // TEXT | MEMO
            return new JValue(s);
    }
}
```

### 7.3 JSON payload cuối cùng

```json
{
  "idchamsoc": 1001,
  "maloai": "CS_C23",
  "mabn": "63408",
  "makb": "KB_DEMO_001",
  "maba": "010307/26",
  "iddienbien": 88123,
  "ngaychamsoc": "2026-03-31",
  "hanhchinh": { "tenbn": "...", "ms": "38/BV2" },
  "thongtinchung": { "co_diung": false, "ghichu_dd": "..." },
  "chandoandd": [ { "stt": 1, "ma": "HH", "chandoan": "...", "muctieu": "..." } ],
  "cot": [
    {
      "thutu": 1,
      "ngay": "2026-03-31",
      "gio": "07:00",
      "manv": "DD0123",
      "ma_phancap": "3",
      "giatri": {
        "VS_MACH": 134,
        "VS_NHIETDO": 37.5,
        "TT_DANIEM": "HONG",
        "DD_CHEDOAN": ["CHAO", "SUA"]
      },
      "mahoa": {
        "T": ["1"],
        "C": ["C2", "C3", "C7", "C13", "C121"],
        "TV": ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"]
      }
    }
  ]
}
```

### 7.4 Quy tắc JSON

- Số phải là JSON number, không phải chuỗi.
- Boolean phải là JSON boolean.
- Danh mục đơn lưu mã string.
- Danh mục nhiều lựa chọn lưu JSON array mã string.
- `DM_TEXT` lưu `{ "ma": "...", "txt": "..." }`.
- Ô rỗng **không đưa vào** `giatri`.
- Mã tự do trong `mahoa` lưu `{ "txt": "..." }`.
- Ngày dùng `yyyy-MM-dd`, giờ dùng `HH:mm`.
- Không serialize `DBNull`.

---

## 8. Validate client

### 8.1 PhieuValidator (thuần, không DevExpress)

```csharp
// Từ PhieuValidator.cs
public IList<ValidationError> Validate(
    CsPhieuChamSocModel phieu,
    IEnumerable<ChiTieuModel> chiTieuApDung,
    IEnumerable<string> requiredMaso = null)
```

**Thứ tự validate:**

1. Phiếu phải có ít nhất 1 cột thời điểm (`NO_COLUMN`).
2. Không trùng `(ngay + gio)` giữa các cột (`DUP_TIME`).
3. Chỉ tiêu `SO`: giá trị phải là số (`BAD_NUMBER`).
4. `SO` có `gt_min`/`gt_max`: phải nằm trong khoảng (`MIN`, `MAX`).
5. (Tùy chọn) Chỉ tiêu bắt buộc phải có giá trị ở mọi cột (`REQUIRED`).

### 8.2 Thông báo lỗi

```
Cột 03 - 13:00 - Nhiệt độ: giá trị 45 vượt mức tối đa 43.
Cột 02 - 10:00 - trùng thời điểm với cột 01 (2026-03-31 10:00).
```

### 8.3 Luồng lưu

```csharp
private void btnLuu_Click(object sender, EventArgs e)
{
    FlushGridToModel();  // CloseEditor + UpdateCurrentRow + BuildModel

    // Validate trước khi lưu
    var chiTieu = _ctx.GetChiTieuApDung(_phieu.Maloai);
    var validator = new PhieuValidator();
    var loi = validator.Validate(_phieu, chiTieu);
    if (loi.Count > 0)
    {
        // Hiện lỗi, KHÔNG ghi file/DB
        XtraMessageBox.Show(BuildErrorMessage(loi), "Lỗi dữ liệu");
        return;
    }

    try
    {
        var path = _phieuFile.SaveAs(_phieu);   // demo: ghi file
        // Hệ thống thật: _repo.Luu(payload) → cs_luu_phieuchamsoc(jsonb, mode, manv)
        LoadFile(path);  // round-trip: nạp lại từ file/DB
    }
    catch (PostgresException ex)
    {
        XtraMessageBox.Show(ex.MessageText);  // message nghiệp vụ từ RAISE EXCEPTION
    }
}
```

### 8.4 Khi lỗi

- Không đóng form.
- Giữ nguyên dữ liệu trên màn hình để sửa.
- Không retry tự động khi lỗi validation.
- Chỉ cho retry khi lỗi connection tạm thời và người dùng bấm retry.

---

## 9. Log

### 9.1 Client log tối thiểu

| Event | Khi nào |
|---|---|
| `FORM_OPEN` | mở form |
| `CONFIG_LOAD` | tải metadata |
| `NEW_CLICK` | tạo mới |
| `COLUMN_ADD` | thêm cột |
| `COLUMN_COPY` | copy cột |
| `COLUMN_DELETE` | xóa cột trong bộ nhớ |
| `SAVE_CLICK` | bấm lưu |
| `SAVE_SUCCESS` | function/file thành công |
| `SAVE_ERROR` | function/file lỗi |
| `LOCK_CLICK` | khóa |
| `UNLOCK_CLICK` | mở khóa |
| `DELETE_SOFT` | xóa mềm |
| `JSON_EXPORT` | xuất JSON |

> Payload log lớn phải có cấu hình `LogFullPayload=true/false`; mặc định demo = true.

---

## 10. CRUD và trạng thái

| Thao tác | Mode function | Điều kiện |
|---|---|---|
| Tạo | `INSERT` | phiếu chưa có |
| Lưu | `SAVE` | tự nhận insert/update |
| Sửa | `UPDATE` | `trangthai <> 3`, `xoa=0` |
| Xóa | `DELETE_SOFT` | yêu cầu lý do |
| Khóa | `LOCK` | người dùng thực hiện |
| Mở khóa | `UNLOCK` | quyền phù hợp, ghi lý do |
| Cập nhật header | `UPDATE_HEADER` | không thay cột thời điểm |

**Trạng thái:**

```
0 = nháp
1 = đã lưu
2 = đã ký nghiệp vụ (nếu có)
3 = đã khóa
```

Form chỉ cho edit khi `xoa=0` và `trangthai != 3`.

---

## 11. Test case kỹ thuật

### 11.1 Grid

- [ ] `CS_C23` có đúng các dòng theo `apdung`.
- [ ] `CS_C1` có đúng các dòng khác `CS_C23`.
- [ ] Nhóm cha/con hiển thị đúng.
- [ ] Cột rỗng vẫn tồn tại.
- [ ] Copy cột không copy ngày/giờ/nhân viên.
- [ ] Editor đúng kiểu theo `kieunhap`.
- [ ] `RepositoryItem` không bị tạo lặp khi scroll.

### 11.2 JSON

- [ ] Số là number.
- [ ] Danh mục là mã.
- [ ] Danh mục nhiều là array.
- [ ] `DM_TEXT` giữ cả mã và text.
- [ ] Ô rỗng không sinh key.
- [ ] Mã tự do nằm trong `mahoa`.
- [ ] JSON parse lại không mất dữ liệu Unicode tiếng Việt.

### 11.3 Lưu

- [ ] Insert payload Linh Đan tạo được phiếu.
- [ ] Update chỉ đổi một ô nhưng không mất các ô khác.
- [ ] Header-only update không mất cột.
- [ ] Phiếu khóa bị từ chối sửa.
- [ ] Trùng ngày/giờ bị rollback.
- [ ] Mã lạ bị rollback.
- [ ] Sai min/max bị rollback.
- [ ] Log có `SAVE_SUCCESS` hoặc `SAVE_ERROR`.

---

## 12. Áp vào hệ thống hiện tại

### 12.1 Phần đã sẵn sàng

| Thành phần | File | Sẵn sàng? |
|---|---|---|
| DTO | `PhieuChamSocModel.cs`, `ConfigModels.cs`, `TableModels.cs` | ✅ Đúng contract JSONB |
| Logic thuần | `PhieuValidator.cs`, `ValueTokenMapper.cs`, `MaHoaParser.cs` | ✅ Không phụ thuộc DevExpress |
| JSONC loader | `JsoncDocument.cs`, `JsoncFileService.cs` | ✅ Bỏ comment trước deserialize |
| Grid động | `DynamicGridBuilder.cs` | ✅ Pivot DataTable + CustomRowCellEdit |
| Editor cache | `DemoEditorFactory.cs` | ✅ Cache theo maso |
| Payload builder | `GridPayloadMapper.cs` | ✅ Gom grid → model |
| Form demo | `frmDemoPhieuChamSoc.cs` | ✅ Nạp, tạo, sửa, lưu, in |

### 12.2 Phần cần bổ sung khi ráp hệ thống thật

| Thành phần | Lý do |
|---|---|
| `PhieuChamSocRepository.cs` | Gọi `cs_luu_phieuchamsoc`, `cs_get_cauhinh`, `cs_ds_phieuchamsoc`, `cs_get_phieuchamsoc` qua Npgsql |
| `frmPhieuChamSocList` | Tách form danh sách (demo gộp chung) |
| `frmPhieuJsonViewer` | Xem JSON payload gửi vào/nhận từ function |
| `DM_TEXT` editor | `RepositoryItemComboBoxEdit` + `TextEditStyle.Standard` (chưa implement) |
| Phân quyền `PCS_MOKHOA` | Quyết định ai được mở khóa |
| `hocham` cột `dmnhanvien` | Bổ sung cột (CN ĐD / ĐD CĐ / CĐ ĐD) |
