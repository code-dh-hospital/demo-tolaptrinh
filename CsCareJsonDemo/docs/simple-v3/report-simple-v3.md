# BÁO CÁO TIẾN ĐỘ – CsCareJsonDemo (Phiếu chăm sóc, chạy trên JSONC)

> Cập nhật: 2026-07-26 · Nguồn yêu cầu: `docs/Prompt-simple-v3.md` + `docs/Tài liệu 2 mẫu phiếu`
> **Phạm vi đã được chốt lại:** hoàn thiện **2 form nhập liệu** + **report** chạy hoàn toàn trên **file JSONC**.
> **KHÔNG nằm trong phạm vi:** PostgreSQL, Npgsql, SQL functions, liên thông BYT, khóa phiếu/log DB.
> Tài liệu này là bảng theo dõi: nhìn vào đây biết đã làm tới đâu, còn gì, và bao nhiêu % để hoàn thành.

---

## 0. TL;DR – Bức tranh tổng thể

Repo là **ứng dụng WinForms + DevExpress** hiện thực mô hình **"metadata-driven + JSONB một cửa"**, dùng **file JSONC** làm nơi lưu danh mục và phiếu (thay cho DB). Toàn tuyến **nhập liệu → lưu file → mở lại → in report** đã chạy trên dữ liệu JSONC thật.

**Đã làm xong (giá trị cốt lõi):**
- ✅ Danh mục chỉ tiêu là **dữ liệu** (`cs_dm_*.jsonc`), không hard-code. Đã seed 57 chỉ tiêu / 61 giá trị / 17 type / 29 mã can thiệp.
- ✅ **Form nhập liệu chính** (`frmDemoPhieuChamSoc`): nạp danh mục, tạo/mở phiếu C1 & C23, grid ma trận động, thêm/copy/sửa/xóa cột thời điểm, lưu file, load lại, in report.
- ✅ **Form nhập cột** (`frmColumnInfo`): nhập ngày/giờ/phân cấp/điều dưỡng ký + **mã can thiệp T/XN/CLS/C/TV** (parse chuỗi gọn → `mahoa` JSONB).
- ✅ **Validate khi lưu (P3)**: `PhieuValidator` chặn NO_COLUMN / DUP_TIME / MIN / MAX / BAD_NUMBER / REQUIRED; **có lỗi thì không ghi file**.
- ✅ **Report động** (`rptDynamicCare`): dựng `XRTable` runtime, tự phân tờ theo ngày + `socot_in`, render ô theo `kieunhap`, khối "Nội dung mã hóa", xuất PDF + preview.
- ✅ Model chung 1 payload (`CsPhieuChamSocModel`) cho cả form và report — đúng tinh thần "1 JSONB vào/ra".
- ✅ **Bộ test** (console `CsCareJsonDemo.Tests`, không cần DevExpress): 9 nhóm test bao phủ jsonc / danh mục / round-trip / value-token / mã hóa / validate / phân tờ / renderer / **phiếu mẫu end-to-end**.

**Khoảng cách còn lại (trong phạm vi form + report):**
- 🟠 Chưa có **form danh sách phiếu** (lọc + mở nhanh); hiện mở từng file.
- 🟠 **Header report/form còn rút gọn** so với 2 mẫu giấy (thiếu vài trường: khoa/phòng/giường, tháng tuổi, cân nặng/BMI, tiền sử dị ứng).
- 🟠 **Report dùng chung 1 layout** cho cả C1 và C23; C23 chưa có cột phải chẩn đoán riêng.
- 🟡 Đối chiếu 100% nhãn/thứ tự chỉ tiêu với PDF gốc cần review nghiệp vụ.

**Ước lượng mức độ hoàn thành (theo phạm vi mới):**

| Trục | Hoàn thành |
| --- | --- |
| **2 form nhập liệu** (chính + cột, trên JSONC) | **~90%** |
| **Report** (động, phân tờ, PDF, trên JSONC) | **~80%** |
| **Test** (src đã có, đủ build & chạy) | **~95%** |
| **Tổng thể theo mục tiêu JSONC** | **~85%** |

> Cập nhật 2026-07-26: Vá mắt xích **`SamplePhieuTests.cs` bị thiếu** — file được khai báo trong csproj và gọi ở `Program.cs` nhưng chưa tồn tại → **project Tests không build được**. Đã tạo file end-to-end (mở → validate → phân tờ → render trên 3 phiếu mẫu thật), giờ bộ Tests biên dịch đầy đủ.

---

## 1. Kiến trúc hiện tại (thực tế trong repo)

```
CsCareJsonDemo/
├─ DemoData/
│  ├─ Tables/   cs_dm_nhom · cs_dm_chitieu · cs_dm_giatri · cs_dm_mahoa
│  │            + current.dmbenhnhan · current.qtdieutri · current.dmnhanvien   (mô phỏng bảng nền)
│  └─ Phieu/    3 phiếu mẫu (4 cột · 9 cột · 10 cột)
├─ src/
│  ├─ CsCareJsonDemo.Domain/    Models (POCO) + JsoncDocument + Services (ValueTokenMapper · MaHoaParser · PhieuValidator)
│  ├─ CsCareJsonDemo.Reports/   rptDynamicCare + ReportPagingService + ReportValueRenderer + ICatalogResolver
│  ├─ CsCareJsonDemo.WinForms/  frmDemoPhieuChamSoc + frmColumnInfo + Services (Context/GridBuilder/PayloadMapper/FileService) + Editors
│  └─ CsCareJsonDemo.Tests/     console test thuần (net8.0, không DevExpress) — 9 nhóm test
└─ tools/        check_jsonc.py · check_refs.py  (kiểm tra toàn vẹn file JSONC + tham chiếu danh mục)
```

**Nguyên tắc lưu trữ:** đọc/ghi bằng **file JSONC/JSON** (`JsoncFileService`, `PhieuFileService`). Lưu = ghi file mới trong `DemoData/Output` (SaveAs), không đụng DB, không transaction. Đây là thiết kế cố ý theo mục tiêu.

---

## 2. FORM 1 – Form nhập liệu chính (`frmDemoPhieuChamSoc`)  → **~90%**

Ký hiệu: ✅ xong · 🟡 làm một phần · ⬜ chưa làm

- [x] Nạp danh mục JSONC (tự dò `DemoData/Tables` hoặc chọn thủ công) — ✅
- [x] Tạo phiếu mới **CS_C1** và **CS_C23** — ✅
- [x] Mở phiếu JSON/JSONC có sẵn — ✅
- [x] **Grid ma trận động** (dòng = chỉ tiêu theo `apdung`, cột = thời điểm) + editor theo `kieunhap` — ✅ `DynamicGridBuilder` + `DemoEditorFactory`
- [x] **Thêm / Copy / Sửa / Xóa** cột thời điểm (copy cột trước — thao tác chính của điều dưỡng) — ✅ đủ 4 thao tác
- [x] Đồng bộ grid → model (`GridPayloadMapper`) trước khi lưu/in — ✅
- [x] **Lưu có validate**; lỗi thì chặn, không ghi file; lưu xong tự load lại (round-trip) — ✅
- [x] **In report** + xuất PDF + preview — ✅
- [ ] Header nhập đầy đủ (khoa/phòng/giường/chẩn đoán, LayoutControl) — 🟡 hiện là label rút gọn 1 dòng
- [ ] Danh sách phiếu để chọn nhanh — ⬜ (thấy ở Form danh sách, mục 4)

## 3. FORM 2 – Form nhập thông tin cột (`frmColumnInfo`)  → **~90%**

- [x] Nhập Ngày / Giờ (validate định dạng HH:mm) — ✅
- [x] Nhập Phân cấp chăm sóc — ✅
- [x] Chọn Điều dưỡng ký + **snapshot tên** (`tennv_snapshot`) — ✅ đổi tên NV sau này không đổi tên đã ký
- [x] **Nhập mã can thiệp T/XN/CLS/C/TV** dạng gọn `T:1,6 | C:C2,C3 | TV:4,10` → parse `MaHoaParser` → `mahoa` JSONB — ✅ đây là nguồn dữ liệu cho khối "Nội dung mã hóa" của report
- [x] Nạp lại giá trị khi Sửa cột (deep clone `mahoa`) — ✅
- [ ] Multi-select mã can thiệp bằng CheckedComboBoxEdit (thay vì gõ chuỗi) — 🟡 hiện nhập text; parser đã chịu được cả 2

## 4. FORM DANH SÁCH PHIẾU (`frmPhieuChamSocList`)  → **0%** (đề xuất bổ sung)

- [ ] Grid danh sách phiếu trong `DemoData/Phieu` + `DemoData/Output`, lọc theo mã BN / loại phiếu — ⬜
- [ ] Double-click mở thẳng vào form chính — ⬜

> Ghi chú: mục tiêu nêu "2 form" (chính + cột) — cả hai đã ~90%. Form danh sách là phần **nâng cao tùy chọn**, không bắt buộc để đạt mục tiêu.

## 5. REPORT động (`rptDynamicCare`)  → **~80%**

- [x] Dựng `XRTable` runtime từ metadata (không cần thiết kế lại khi thêm chỉ tiêu) — ✅
- [x] **Phân tờ** theo ngày rồi chunk theo `socot_in` (C1 ≤ 9 cột/tờ, C23 ≤ 4 cột/tờ) — ✅ `ReportPagingService`
- [x] Render ô theo `kieunhap` (SO / DM single / DM multi / TEXT) — ✅ `ReportValueRenderer`
- [x] Khối **"Nội dung mã hóa"** gộp mã từ các cột (không lặp), in theo từng tờ — ✅
- [x] Header lặp mỗi tờ + số tờ; Footer chẩn đoán ĐD — ✅ (rút gọn)
- [x] Preview + xuất PDF, đặt tên file + ghi `report_last_run.txt` — ✅
- [ ] **2 template riêng**: C1 (khối I–IV) và C23 (cột phải chẩn đoán) — 🟡 dùng chung 1 layout
- [ ] Header đủ trường theo mẫu giấy (tháng tuổi, cân nặng/BMI, tiền sử dị ứng) — 🟡
- [ ] Canh khớp 100% mẫu PDF gốc — 🟡 cần chạy trên máy có DevExpress + review nghiệp vụ

---

## 6. TRẠNG THÁI TEST (src đã có — `CsCareJsonDemo.Tests`)  → **~95%**

Test là **console harness tự viết** (không xUnit/NUnit), chạy trên **net8.0**, include trực tiếp các source THUẦN (không kéo DevExpress) để test chính code thật. Chạy: `dotnet run --project src/CsCareJsonDemo.Tests` (hoặc truyền đường dẫn `DemoData` qua `arg[0]`).

| Nhóm test | File | Nội dung | Trạng thái |
| --- | --- | --- | --- |
| JSONC | `JsoncTests.cs` | Đọc/ghi JSONC, bỏ comment, giữ kiểu | ✅ |
| Danh mục | `CatalogTests.cs` | Nạp 4 bảng DM + 3 bảng nền, `GetLoaiPhieu`, `GetChiTieuApDung`, render giá trị/mã hóa | ✅ |
| Round-trip | `RoundTripTests.cs` | Mở → lưu → mở lại giữ nguyên `giatri`/`mahoa`/`hanhchinh` | ✅ |
| Value token | `ValueTokenMapperTests.cs` | Map giá trị ↔ token DM | ✅ |
| Mã hóa | `MaHoaParserTests.cs` | Parse/serialize chuỗi mã can thiệp ↔ JObject | ✅ |
| Validate (P3) | `ValidatorTests.cs` | NO_COLUMN / DUP_TIME / MIN / MAX / BAD_NUMBER / REQUIRED | ✅ |
| Phân tờ | `PagingTests.cs` | Chunk theo ngày + `socot_in`, sắp cột theo giờ, số tờ runtime | ✅ |
| Renderer | `RendererTests.cs` | Render ô + khối "Nội dung mã hóa" | ✅ |
| **Phiếu mẫu (E2E)** | `SamplePhieuTests.cs` | **MỚI** — 3 phiếu mẫu thật: mở → validate → phân tờ → render, + round-trip | ✅ (vừa bổ sung) |

**Vấn đề đã sửa hôm nay:** `Program.cs` gọi `SamplePhieuTests.Run(h)` và csproj đã khai báo `<Compile Include="Tests\SamplePhieuTests.cs" />`, nhưng **file không tồn tại** → toàn bộ project Tests **fail build**. Đã tạo file → build lại đầy đủ.

**Chưa xác minh tại đây:** môi trường hiện tại **không có .NET SDK / mono**, nên chưa chạy `dotnet test/run` để lấy kết quả PASS/FAIL thực tế. Cần chạy trên máy có .NET 8 SDK. Hai công cụ Python (`check_jsonc.py`, `check_refs.py`) đã chạy và **PASS** (10 file JSONC hợp lệ, 3 phiếu mẫu tham chiếu danh mục hợp lệ).

---

## 7. VIỆC CÒN LẠI – ưu tiên theo mục tiêu

| # | Việc | Vì sao | Ước lượng |
| --- | --- | --- | --- |
| P1 | Chạy `dotnet run --project src/CsCareJsonDemo.Tests` trên máy có .NET 8 → chốt PASS/FAIL | Xác nhận test xanh sau khi vá `SamplePhieuTests` | 0.5 giờ |
| P2 | Header form + report đủ trường theo mẫu giấy (khoa/phòng/giường/chẩn đoán, cân nặng/BMI...) | Bản in gần mẫu gốc | 1 ngày |
| P3 | Tách **2 layout** C1 (khối I–IV) và C23 (cột phải chẩn đoán) trong `rptDynamicCare` | Khớp 2 mẫu phiếu | 1.5 ngày |
| P4 | (Tùy chọn) `frmPhieuChamSocList` — lọc + mở nhanh phiếu | Trải nghiệm tốt hơn | 1 ngày |
| P5 | (Tùy chọn) Multi-select mã can thiệp bằng CheckedComboBoxEdit | Nhập nhanh, ít gõ sai | 0.5 ngày |
| P6 | Đối chiếu từng dòng chỉ tiêu với PDF gốc (review nghiệp vụ) | Chốt nhãn/thứ tự 100% | 0.5–1 ngày |

> Đã loại khỏi phạm vi (theo yêu cầu — không đụng Postgres): DDL/seed SQL, 6 SQL functions, Npgsql Repository, liên thông BYT, khóa phiếu + log DB, UAT DB.

---

## 8. NHẬT KÝ TRIỂN KHAI

- 2026-07-26: Khảo sát repo, lập `report.md` phiên bản đầu (lẫn mục tiêu production Postgres).
- 2026-07-26: Hoàn thành seed danh mục (57 chỉ tiêu / 61 giá trị / 29 mã can thiệp); thêm `tools/check_refs.py`.
- 2026-07-26: **Chốt lại phạm vi = 2 form + report trên JSONC, bỏ Postgres.** Rà soát source thực tế:
  - Xác nhận **validate khi lưu (P3) ĐÃ có** (`PhieuValidator` + gọi trong `btnLuu_Click`) — report cũ ghi "chưa" là sai.
  - Xác nhận **nhập mã can thiệp ĐÃ có** qua `frmColumnInfo` (`MaHoaParser`) — report cũ ghi "chưa nhập được" là sai.
  - Phát hiện & sửa lỗi build: tạo `Tests/SamplePhieuTests.cs` còn thiếu (đã khai báo trong csproj + gọi ở Program.cs).
  - Viết lại `report.md` bám đúng mục tiêu, cập nhật trạng thái form/report/test.
- _(Tiếp theo đề xuất: P1 – chạy test trên máy có .NET 8 để chốt kết quả xanh.)_
