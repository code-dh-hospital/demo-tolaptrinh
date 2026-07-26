# SPEC-DB — Thông số kỹ thuật Cơ sở dữ liệu Phiếu chăm sóc

> **Stack:** PostgreSQL 11 · Schema `current`  
> **Phạm vi:** App demo độc lập + nền tảng ráp vào hệ thống thật  
> **Nguồn sự thật:** `docs/Plan/PLAN.md` (PLAN v3 + NHÁP v2 + TECH-01/02)  
> **Tiền tố bắt buộc:** mọi bảng mới bắt đầu bằng `cs_`

---

## Mục lục

1. [Danh sách bảng dữ liệu cần bổ sung](#1-danh-sách-bảng-dữ-liệu-cần-bổ-sung)
2. [Dữ liệu mẫu dạng bảng](#2-dữ-liệu-mẫu-dạng-bảng)
3. [Quy tắc tạo script](#3-quy-tắc-tạo-script)
4. [Tạo các script theo plan](#4-tạo-các-script-theo-plan)

---

## 1. Danh sách bảng dữ liệu cần bổ sung

### 1.0 Tổng quan kiến trúc

```
current.dmbenhnhan (có sẵn)     current.qtdieutri (có sẵn)     current.dmnhanvien (có sẵn)
       │ mabn                          │ mabn, makb, maba, iddienbien    │ manv
       └───────────┬───────────────────┘                                │
                   ▼                                                    │
          cs_phieuchamsoc (BẢNG 05) ◄────────────────────────────────────┘ manvtao
                   │ 1
                   │ n
                   ▼
          cs_phieuchamsoc_ct (BẢNG 06) ── 1 dòng = 1 cột thời điểm
                   │
                   │ giatri jsonb = { maso_chitieu: value }
                   │ mahoa  jsonb = { nhom: [ma | {txt}] }
                   │
    ┌──────────────┼──────────────┐
    │              │              │
 cs_dm_nhom    cs_dm_chitieu   cs_dm_mahoa
 (BẢNG 01)     (BẢNG 02)       (BẢNG 04)
    │              │              │
    └──────► cs_dm_giatri ◄──────┘
             (BẢNG 03)

cs_log_xuly (BẢNG 07) ── audit toàn bộ thao tác
cs_schema_version ── version migration
```

### 1.1 BẢNG 01: `current.cs_dm_nhom`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Danh mục nhóm hiển thị ở cột thứ nhất của phiếu. Có tự tham chiếu `maso_cha` để hỗ trợ nhóm cha/con nhiều cấp (VD: `HOHAP → HOHAP_MAY`, `HOHAP → HOHAP_OXY`). |
| **Lưu dữ liệu gì** | Mã nhóm (`maso`), diễn giải (`diengiai`), nhóm cha (`maso_cha`), thứ tự (`thutu`), mã liên thông (`lienthong` jsonb). |
| **Phục vụ việc gì** | Dựng form: group dòng theo nhóm. Dựng report: cột nhãn nhóm, merge ô theo nhóm. Mã liên thông map sang BYT/HL7-FHIR. |

| Cột | Kiểu | Null | Ý nghĩa |
|---|---|---|---|
| `id` | `bigserial` | không | khóa kỹ thuật |
| `maso` | `varchar(40)` | không | mã ổn định, **không bao giờ đổi** (dùng trong cấu hình) |
| `diengiai` | `varchar(300)` | không | tên nhóm in trên phiếu |
| `maso_cha` | `varchar(40)` | có | nhóm cha, null nếu nhóm gốc |
| `thutu` | `int` | không | thứ tự hiển thị |
| `lienthong` | `jsonb` | không | mã liên thông nhiều hệ thống, VD `{"BYT":"HH","FHIR":"respiratory"}` |
| `xoa` | `smallint` | không | 0 sử dụng, 1 đã xóa mềm |
| `ngaytao` | `timestamp` | không | thời điểm tạo |
| `manvtao` | `varchar(30)` | có | nhân viên tạo |

### 1.2 BẢNG 02: `current.cs_dm_chitieu`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Mỗi dòng = 1 dòng nhập liệu của phiếu. Bảng quyết định dòng nào xuất hiện, nhập kiểu gì, áp dụng cho phiếu nào. |
| **Lưu dữ liệu gì** | Mã chỉ tiêu (`maso` — là key trong JSONB `giatri`), nhóm (`manhom`), kiểu nhập (`kieunhap`), danh mục tham chiếu (`type_dm`), min/max, đơn vị, công thức tính, áp dụng cho loại phiếu nào (`apdung` jsonb). |
| **Phục vụ việc gì** | Sinh dòng grid động trong form. Chọn editor theo `kieunhap`. Validate min/max. Render nhãn + đơn vị trong report. `apdung ? maloai` + thứ tự trong `apdung` quyết định dòng nào xuất hiện và thứ tự. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `id` | `bigserial` | khóa kỹ thuật |
| `maso` | `varchar(60)` | mã ổn định, **là key trong JSONB `giatri`** — KHÔNG BAO GIỜ ĐỔI |
| `manhom` | `varchar(40)` | nhóm thuộc BẢNG 01 |
| `maso_cha` | `varchar(60)` | chỉ tiêu cha nếu cần cấp hiển thị phụ |
| `diengiai` | `varchar(500)` | tên chỉ tiêu |
| `kieunhap` | `varchar(20)` | `SO` \| `TEXT` \| `MEMO` \| `DM` \| `DM_TEXT` \| `BOOL` \| `TINH` |
| `type_dm` | `varchar(60)` | loại danh mục trong BẢNG 03 khi `kieunhap = DM/DM_TEXT` |
| `chon_nhieu` | `boolean` | cho phép nhiều giá trị (danh mục nhiều lựa chọn) |
| `donvi` | `varchar(50)` | đơn vị in cạnh nhãn |
| `gt_min` | `numeric(14,4)` | giá trị nhỏ nhất |
| `gt_max` | `numeric(14,4)` | giá trị lớn nhất |
| `batbuoc` | `boolean` | bắt buộc nhập hay không |
| `congthuc` | `text` | công thức nếu `kieunhap = TINH` (VD: BMI) |
| `apdung` | `jsonb` | VD `{"CS_C1":20,"CS_C23":20}` — key=loại phiếu, value=thứ tự |
| `lienthong` | `jsonb` | mã BYT, LIS, FHIR... |
| `xoa` | `smallint` | 0 sử dụng, 1 đã xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

**Bảng kiểu nhập (`kieunhap`) và editor tương ứng:**

| `kieunhap` | Editor DevExpress | Lưu trong `giatri` jsonb | Ví dụ |
|---|---|---|---|
| `SO` | `RepositoryItemSpinEdit` | number | `134` |
| `TEXT` | `RepositoryItemTextEdit` | string | `"90/50"` |
| `MEMO` | `RepositoryItemMemoExEdit` | string | `"bé tỉnh môi hồng..."` |
| `DM` | `LookUpEdit` / `CheckedComboBoxEdit` | string hoặc array | `"TINHTAO"` · `["CHAO","SUA"]` |
| `DM_TEXT` | `ComboBoxEdit` + ô text | object | `{"ma":"1","txt":"1 l/p"}` |
| `BOOL` | `CheckEdit` | boolean | `true` |
| `TINH` | TextEdit readonly | number | `16.62` (BMI) |

### 1.3 BẢNG 03: `current.cs_dm_giatri`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Danh mục lựa chọn dùng chung. Cũng lưu cả thông tin loại phiếu (`type='LOAIPHIEU'`). |
| **Lưu dữ liệu gì** | Mã giá trị (`maso`), diễn giải (`diengiai`), loại danh mục (`type`), thuộc tính (`thuoctinh` jsonb — điểm số, cấu hình layout, tham số), mã liên thông. |
| **Phục vụ việc gì** | Nạp dropdown/lookup cho editor. Render mã → diễn giải trong report. Cấu hình loại phiếu (MS biểu mẫu, số cột in, layout) nằm ở đây thay vì bảng riêng. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `id` | `bigserial` | khóa kỹ thuật |
| `type` | `varchar(60)` | nhóm danh mục: `TRIGIAC`, `DANIEM`, `OXY`, `BRADEN`, `LOAIPHIEU`, `NHOMMAHOA`, `PCCS`... |
| `maso` | `varchar(60)` | mã lựa chọn |
| `diengiai` | `varchar(500)` | nhãn hiển thị/in |
| `thuoctinh` | `jsonb` | điểm số, cấu hình layout, tham số |
| `lienthong` | `jsonb` | mã liên thông |
| `thutu` | `int` | thứ tự |
| `xoa` | `smallint` | 0 dùng, 1 xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

> **Đặc biệt:** Loại phiếu cũng nằm ở đây (`type='LOAIPHIEU'`), phần đặc thù nhét vào `thuoctinh`. Đỡ được 1 bảng. VD: `{"ms":"38/BV2","socot_in":4,"layout":"C23"}`.

### 1.4 BẢNG 04: `current.cs_dm_mahoa`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Danh mục mã hóa cho phần "II. Nội dung mã hóa đang thực hiện" ở cuối phiếu in. |
| **Lưu dữ liệu gì** | Nhóm mã (`nhom` — `T`, `XN`, `CLS`, `C`, `TV`, `PCCS`), mã (`maso`), diễn giải (`diengiai`), mã liên thông. |
| **Phục vụ việc gì** | Nạp `CheckedComboBoxEdit` cho 5 dòng mã hóa cuối grid. Render khối "Nội dung mã hóa" trong report footer. Thống kê số lượt mã hóa theo nhóm. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `id` | `bigserial` | khóa kỹ thuật |
| `nhom` | `varchar(20)` | `T`, `XN`, `CLS`, `C`, `TV`, `PCCS` |
| `maso` | `varchar(60)` | mã trong nhóm (VD: `1`, `C2`, `C121`) |
| `diengiai` | `text` | nội dung mã |
| `lienthong` | `jsonb` | mã liên thông |
| `thutu` | `int` | thứ tự in |
| `xoa` | `smallint` | 0 dùng, 1 xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

### 1.5 BẢNG 05: `current.cs_phieuchamsoc`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Quản lý `idchamsoc`, thông tin chung của một lần chăm sóc/diễn biến và trạng thái nghiệp vụ. |
| **Lưu dữ liệu gì** | Header phiếu: mã BN, mã KB, mã BA, diễn biến, loại phiếu, ngày chăm sóc, snapshot hành chính (jsonb), thông tin chung (jsonb — dị ứng, ghi chú ĐD, bàn giao), chẩn đoán ĐD (jsonb), trạng thái (nháp/đã ký/đã khóa), xóa mềm, tháng/năm kiểm tra. |
| **Phục vụ việc gì** | Tra cứu danh sách phiếu theo BN/đợt/diễn biến. Lưu header khi `cs_luu_phieuchamsoc`. Khóa/mở khóa/xóa mềm qua function. Truy vấn theo tháng/năm qua `thangkt`/`namkt`. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `idchamsoc` | `bigserial` | khóa chính phiếu |
| `mabn` | `varchar(30)` | mã bệnh nhân |
| `makb` | `varchar(30)` | mã khám/đợt điều trị |
| `maba` | `varchar(40)` | mã bệnh án |
| `iddienbien` | `bigint` | lấy từ `current.qtdieutri` |
| `maloai` | `varchar(30)` | `CS_C1` hoặc `CS_C23` |
| `ngaychamsoc` | `date` | ngày nghiệp vụ của phiếu (khác ngày cột) |
| `hanhchinh` | `jsonb` | snapshot: tenbn, ngaysinh, gioitinh, tenkhoa, phong, giuong, chandoan, ms, idbn |
| `thongtinchung` | `jsonb` | dị ứng, ghi chú ĐD, bàn giao |
| `chandoandd` | `jsonb` | chẩn đoán ĐD + mục tiêu + kết quả |
| `manvtao` | `varchar(30)` | nhân viên tạo |
| `manvky` | `varchar(30)` | nhân viên ký |
| `trangthai` | `smallint` | 0 nháp, 1 đã lưu, 2 đã ký, 3 đã khóa |
| `xoa` | `smallint` | 0 sử dụng, 1 đã xóa mềm |
| `thangkt` | `smallint` | tháng kiểm tra/truy vấn (tính bằng `EXTRACT`) |
| `namkt` | `smallint` | năm kiểm tra/truy vấn |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `ngaysua` | `timestamp` | lần sửa cuối |
| `nguoisua` | `varchar(30)` | tài khoản sửa cuối |

> **`hanhchinh` là snapshot**, không join lại lúc in (BN chuyển phòng/đổi chẩn đoán thì phiếu cũ vẫn đúng).

### 1.6 BẢNG 06: `current.cs_phieuchamsoc_ct`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Một dòng = một cột thời điểm trên phiếu. Toàn bộ chỉ tiêu của thời điểm nằm trong `giatri jsonb`. |
| **Lưu dữ liệu gì** | Thứ tự cột (`thutu`), ngày (`ngay`), giờ (`gio`), mã nhân viên (`manv`), tên snapshot (`tennv_snapshot`), giá trị các chỉ tiêu (`giatri` jsonb), mã hóa can thiệp (`mahoa` jsonb). |
| **Phục vụ việc gì** | Dựng grid động: cột = thời điểm. Render bảng ma trận trong report. Truy vấn thống kê chỉ tiêu số qua expression index. Tự tách tờ khi in theo `socot_in`. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `id` | `bigserial` | khóa kỹ thuật |
| `idchamsoc` | `bigint` | liên kết BẢNG 05 |
| `mabn` | `varchar(30)` | lặp để truy vấn nhanh không cần join |
| `makb` | `varchar(30)` | lặp để truy vấn nhanh |
| `maba` | `varchar(40)` | lặp để truy vấn nhanh |
| `iddienbien` | `bigint` | lặp để truy vấn theo diễn biến |
| `thutu` | `smallint` | thứ tự cột trong phiếu |
| `ngay` | `date` | ngày của cột thời điểm (độc lập với `phieuchamsoc.ngaychamsoc`) |
| `gio` | `time` | giờ của cột thời điểm |
| `manv` | `varchar(30)` | nhân viên thực hiện |
| `tennv_snapshot` | `varchar(300)` | tên in tại thời điểm nhập (tránh đổi tên về sau) |
| `giatri` | `jsonb` | key là `maso` BẢNG 02, value là dữ liệu |
| `mahoa` | `jsonb` | mã `T/XN/CLS/C/TV` và nội dung tự do |
| `xoa` | `smallint` | 0 sử dụng, 1 xóa mềm |
| `thangkt` | `smallint` | tháng truy vấn |
| `namkt` | `smallint` | năm truy vấn |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `ngaysua` | `timestamp` | lần sửa cuối |

> **Ô trống = không có key trong jsonb**, chứ không lưu `null`. Phiếu Cấp 2-3 bỏ trống Huyết áp thì file nhẹ hẳn, mà cột vẫn in ra vì dòng BẢNG 06 vẫn tồn tại.

### 1.7 BẢNG 07: `current.cs_log_xuly`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Audit toàn bộ bước xử lý: mở form, tạo, lưu, sửa, xóa mềm, khóa, in, xuất PDF, lỗi function. |
| **Lưu dữ liệu gì** | Mã phiếu liên quan, hành động (`OPEN`, `INSERT`, `UPDATE`, `DELETE_SOFT`, `LOCK`, `UNLOCK`, `PRINT`, `EXPORT`, `ERROR`), bước (`FORM`, `FUNCTION`, `REPORT`, `DATABASE`), payload (jsonb), kết quả, lỗi, nhân viên, thời gian. |
| **Phục vụ việc gì** | Tra cứu lịch sử thao tác. Điều tra lỗi. Báo cáo audit. Kiểm chứng round-trip. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `id` | `bigserial` | khóa log |
| `idchamsoc` | `bigint` | phiếu liên quan, có thể null khi lỗi trước khi tạo |
| `hanhdong` | `varchar(40)` | `OPEN`, `INSERT`, `UPDATE`, `DELETE_SOFT`, `LOCK`, `UNLOCK`, `PRINT`, `EXPORT`, `ERROR` |
| `buoc` | `varchar(60)` | `FORM`, `FUNCTION`, `REPORT`, `DATABASE` |
| `payload` | `jsonb` | dữ liệu request hoặc snapshot |
| `ketqua` | `varchar(20)` | `SUCCESS` / `ERROR` |
| `loi` | `text` | nội dung lỗi |
| `manv` | `varchar(30)` | người thao tác |
| `thoigian` | `timestamp` | thời điểm |

### 1.8 BẢNG 08: `current.cs_schema_version`

| Thuộc tính | Giá trị |
|---|---|
| **Công dụng** | Version migration. App demo có nút kiểm tra version database khi khởi động. |
| **Lưu dữ liệu gì** | Số version, tên script, thời điểm áp dụng, checksum. |

| Cột | Kiểu | Ý nghĩa |
|---|---|---|
| `version` | `int` | số thứ tự version |
| `script` | `varchar(200)` | tên file script |
| `applied_at` | `timestamp` | thời điểm áp dụng |
| `checksum` | `varchar(100)` | checksum nội dung script |

### 1.9 Bảng demo dữ liệu nền

Nếu database demo chưa có các bảng thật, tạo tối thiểu (có comment ghi rõ: **chỉ dùng khi database đích chưa có bảng tương ứng; khi ráp thật phải map sang schema hiện có, không tạo trùng**):

| Bảng | Cột tối thiểu |
|---|---|
| `current.dmbenhnhan` | `mabn`, `hoten`, `ngaysinh`, `gioitinh` |
| `current.qtdieutri` | `mabn`, `makb`, `maba`, `iddienbien`, `makhoa`, `tenkhoa`, `phong`, `giuong`, `ngayvaovien`, `chandoan` |
| `current.dmnhanvien` | `manv`, `holot`, `ten`, `taikhoan`, `hocham` |

> `hocham` là cột **cần bổ sung** vào `dmnhanvien` (CN ĐD / ĐD CĐ / CĐ ĐD), hiện chưa có. In ra sẽ là `CN ĐD Nguyễn Dương Hồng Như`.

---

## 2. Dữ liệu mẫu dạng bảng

### 2.1 Bệnh nhân demo (`dmbenhnhan`)

| mabn | hoten | ngaysinh | gioitinh |
|---|---|---|---|
| `63408` | Trịnh Ngọc Linh Đan | `2023-05-27` | Nữ |
| `163907` | Dương Trọng Phú | `2026-04-09` | Nam |

**Mục tiêu:** Dữ liệu nền để mở phiếu. `mabn` là khóa liên kết sang `qtdieutri` và `cs_phieuchamsoc`.

### 2.2 Đợt điều trị demo (`qtdieutri`)

| mabn | makb | maba | iddienbien | khoa | phòng | giường | ngayvao | chandoan |
|---|---|---|---|---|---|---|---|---|
| `63408` | `KB_DEMO_001` | `010307/26` | `88123` | Nội Tổng Hợp | Buồng 413 | H029 | `2026-03-28` | `[J06.9] Nhiễm trùng đường hô hấp trên cấp` |
| `163907` | `KB_DEMO_002` | `022580/26` | `88124` | HSTC và Chống độc | Buồng 1 | H014 | `2026-07-12` | `[M30.3] Hội chứng Kawasaki (thể không điển hình)` |

**Mục tiêu:** `iddienbien` từ đây là nguồn của `cs_phieuchamsoc.iddienbien` (Q1). 1 diễn biến → nhiều tờ chăm sóc. Snapshot `hanhchinh` lấy từ đây lúc tạo phiếu.

### 2.3 Nhân viên demo (`dmnhanvien`)

| manv | holot | ten | taikhoan | hocham |
|---|---|---|---|---|
| `DD0123` | Nguyễn Dương Hồng | Như | `nhunhu` | CN ĐD |
| `DD0124` | Nguyễn Huỳnh | Hương | `huongnh` | ĐD |
| `DD0125` | Phan Thị Bích | Ngọc | `bichngoc` | ĐD CĐ |
| `DD0126` | Vũ Thị | Manh | `manhvu` | CN ĐD |
| `DD0127` | Nguyễn Thị Mỹ | Ý | `myy` | CĐ ĐD |

**Mục tiêu:** Q4 — chỉ lưu `manv` trong `cs_phieuchamsoc_ct`. Tên in ra join `dmnhanvien` lúc đọc (`hocham + holot + ten`). `taikhoan` map user đăng nhập sang `manv`.

### 2.4 BẢNG 01 `cs_dm_nhom` — Danh mục nhóm mẫu

| maso | diengiai | maso_cha | thutu | lienthong |
|---|---|---|---|---|
| `NHANDINH` | Nhận định theo dõi | null | 10 | `{}` |
| `SINHTON` | Chỉ số sinh tồn, sinh trắc | null | 20 | `{"BYT":"ST"}` |
| `TOANTHAN` | Toàn thân | null | 30 | `{}` |
| `HOHAP` | Hô hấp | null | 40 | `{"BYT":"HH","FHIR":"respiratory"}` |
| `HOHAP_MAY` | Thở máy | `HOHAP` | 41 | `{}` |
| `HOHAP_OXY` | Thở oxy | `HOHAP` | 42 | `{}` |
| `TUANHOAN` | Tuần hoàn | null | 50 | `{}` |
| `DINHDUONG` | Dinh dưỡng | null | 60 | `{}` |
| `DANLUU` | Dẫn lưu / HMNT | null | 70 | `{}` |
| `DICHVAO` | Dịch vào | null | 80 | `{}` |
| `DICHRA` | Dịch ra | null | 90 | `{}` |
| `COBAN` | Chăm sóc cơ bản | null | 100 | `{}` |
| `TDKHAC` | Theo dõi khác | null | 110 | `{}` |
| `TD_DAU` | Đánh giá thang điểm đau | `TDKHAC` | 111 | `{}` |
| `TD_VT` | Vết thương / vết mổ | `TDKHAC` | 112 | `{}` |
| `TD_LOET` | Theo dõi loét | `TDKHAC` | 113 | `{}` |
| `CANTHIEP` | Can thiệp điều dưỡng | null | 200 | `{}` |

**Mục tiêu:** Cột 1 của phiếu. Tự tham chiếu để lên 3 cấp nhãn (`Hô hấp → Thở máy → Mode/PEEP`). `thutu` quyết định thứ tự group trong grid và report.

### 2.5 BẢNG 02 `cs_dm_chitieu` — Danh sách chỉ tiêu (trích dẫn đầy đủ)

> `apdung`: số = thứ tự hiển thị trong phiếu đó. Không có key = phiếu đó không dùng chỉ tiêu này.

| maso | manhom | diengiai | kieunhap | type_dm | chon_nhieu | donvi | gt_min | gt_max | apdung |
|---|---|---|---|---|---|---|---|---|---|
| `ND_TONGQUAT` | `NHANDINH` | Nhận định theo dõi | `MEMO` | | false | | | | `{"CS_C23":10}` |
| `ND_PHANCAP` | `NHANDINH` | Phân cấp chăm sóc | `DM` | `PCCS` | false | | | | `{"CS_C23":11}` |
| `VS_MACH` | `SINHTON` | Mạch | `SO` | | false | lần/phút | 20 | 250 | `{"CS_C1":20,"CS_C23":20}` |
| `VS_NHIETDO` | `SINHTON` | Nhiệt độ | `SO` | | false | °C | 30 | 43 | `{"CS_C1":21,"CS_C23":21}` |
| `VS_HUYETAP` | `SINHTON` | Huyết áp | `TEXT` | | false | mmHg | | | `{"CS_C1":22,"CS_C23":22}` |
| `VS_IBP` | `SINHTON` | IBP | `TEXT` | | false | mmHg | | | `{"CS_C1":23}` |
| `VS_NHIPTHO` | `SINHTON` | Nhịp thở | `SO` | | false | lần/phút | 5 | 99 | `{"CS_C1":24,"CS_C23":24}` |
| `VS_SPO2` | `SINHTON` | SpO₂ | `SO` | | false | % | 30 | 100 | `{"CS_C1":25,"CS_C23":25}` |
| `VS_CANNANG` | `SINHTON` | Cân nặng | `SO` | | false | kg | 0.5 | 200 | `{"CS_C23":26}` |
| `VS_BMI` | `SINHTON` | BMI | `TINH` | | false | | | | `{"CS_C23":27}` |
| `TT_TRIGIAC` | `TOANTHAN` | Tri giác (AVPU) | `DM` | `AVPU` | false | | | | `{"CS_C1":30,"CS_C23":31}` |
| `TT_DANIEM` | `TOANTHAN` | Da, niêm mạc | `DM` | `DANIEM` | false | | | | `{"CS_C1":31,"CS_C23":30}` |
| `HH_MAY_MODE` | `HOHAP_MAY` | Mode / PEEP | `TEXT` | | false | | | | `{"CS_C1":40}` |
| `HH_MAY_FIO2` | `HOHAP_MAY` | FiO₂ | `SO` | | false | % | 21 | 100 | `{"CS_C1":41}` |
| `HH_MAY_LOAI` | `HOHAP_MAY` | NKQ / MKQ / CPAP | `DM` | `THOMAY` | false | | | | `{"CS_C1":42}` |
| `HH_KIEUTHO` | `HOHAP` | Kiểu thở | `TEXT` | | false | | | | `{"CS_C1":45,"CS_C23":40}` |
| `HH_OXY` | `HOHAP_OXY` | Thở oxy (Canula/Mask/HFNC/Bóp bóng) | `DM` | `OXY` | false | | | | `{"CS_C1":46,"CS_C23":41}` |
| `HH_LITPHUT` | `HOHAP_OXY` | Lít/phút | `SO` | | false | l/p | 0 | 60 | `{"CS_C1":47,"CS_C23":42}` |
| `TH_CVP` | `TUANHOAN` | CVP | `SO` | | false | cmH₂O | -10 | 40 | `{"CS_C1":50}` |
| `TH_MACHTC` | `TUANHOAN` | Tính chất mạch | `DM` | `MACHTC` | false | | | | `{"CS_C1":51,"CS_C23":51}` |
| `TH_DOMAOMACH` | `TUANHOAN` | Thời gian đổ đầy mao mạch | `DM` | `DOMAOMACH` | false | | | | `{"CS_C1":52,"CS_C23":50}` |
| `TH_CATHETER` | `TUANHOAN` | Catheter TMTT – ngoại biên | `TEXT` | | false | | | | `{"CS_C1":53}` |
| `TH_NHANDINHKHAC` | `TUANHOAN` | Nhận định khác | `MEMO` | | false | | | | `{"CS_C1":54}` |
| `DD_CHEDOAN` | `DINHDUONG` | Chế độ ăn | `DM` | `CHEDOAN` | true | | | | `{"CS_C1":60,"CS_C23":60}` |
| `DD_LUONGAN` | `DINHDUONG` | Lượng ăn/lần | `TEXT` | | false | ml | | | `{"CS_C1":61,"CS_C23":61}` |
| `DL_LOAI` | `DANLUU` | Loại dẫn lưu / HMNT | `DM` | `LOAIDANLUU` | false | | | | `{"CS_C1":70}` |
| `DL_TINHTRANG` | `DANLUU` | Tình trạng | `TEXT` | | false | | | | `{"CS_C1":71}` |
| `DL_SOLUONG` | `DANLUU` | Số lượng – Màu sắc | `TEXT` | | false | ml | | | `{"CS_C1":72}` |
| `DV_TRUYEN` | `DICHVAO` | Dịch truyền | `MEMO` | | false | | | | `{"CS_C1":80}` |
| `DV_KHAC` | `DICHVAO` | Dịch khác (ăn, uống…) | `MEMO` | | false | | | | `{"CS_C1":81}` |
| `DV_TONG` | `DICHVAO` | Tổng cộng | `SO` | | false | ml | 0 | 20000 | `{"CS_C1":82}` |
| `DR_NUOCTIEU` | `DICHRA` | Nước tiểu | `TEXT` | | false | | | | `{"CS_C1":90}` |
| `DR_KHAC` | `DICHRA` | Dịch khác (dẫn lưu, chất nôn…) | `TEXT` | | false | | | | `{"CS_C1":91}` |
| `DR_TONG` | `DICHRA` | Tổng cộng | `SO` | | false | ml | 0 | 20000 | `{"CS_C1":92}` |
| `CB_GIACNGU` | `COBAN` | Giấc ngủ, nghỉ ngơi | `TEXT` | | false | | | | `{"CS_C23":100}` |
| `CB_VESINH` | `COBAN` | Vệ sinh cá nhân | `TEXT` | | false | | | | `{"CS_C1":100,"CS_C23":101}` |
| `CB_TINHTHAN` | `COBAN` | Tinh thần | `TEXT` | | false | | | | `{"CS_C23":102}` |
| `CB_VANDONG` | `COBAN` | Vận động – PHCN | `TEXT` | | false | | | | `{"CS_C1":101,"CS_C23":103}` |
| `TD_CANHBAO` | `TDKHAC` | Cảnh báo sớm | `TEXT` | | false | | | | `{"CS_C23":110}` |
| `TD_VIP` | `TDKHAC` | VIP score (viêm tĩnh mạch) | `DM` | `VIP` | false | | | | `{"CS_C1":110,"CS_C23":111}` |
| `TD_NIPS` | `TD_DAU` | Đau NIPS (< 2 tháng) | `DM` | `NIPS` | false | | | | `{"CS_C1":111,"CS_C23":112}` |
| `TD_FLACC` | `TD_DAU` | Đau FLACC (2 tháng–3 tuổi) | `DM` | `FLACC` | false | | | | `{"CS_C1":112,"CS_C23":113}` |
| `TD_FACES` | `TD_DAU` | Đau FACES (> 3 tuổi) | `DM` | `FACES` | false | | | | `{"CS_C1":113,"CS_C23":114}` |
| `TD_BRADEN` | `TDKHAC` | BRADEN (nguy cơ loét) | `DM` | `BRADEN` | false | | | | `{"CS_C1":114,"CS_C23":115}` |
| `TD_MORSE` | `TDKHAC` | MORSE (nguy cơ té ngã) | `DM` | `MORSE` | false | | | | `{"CS_C1":115,"CS_C23":116}` |
| `TD_PHU` | `TDKHAC` | Phù (toàn thân/chi trên/chi dưới) | `DM` | `PHU` | true | | | | `{"CS_C1":116}` |
| `TD_XUATHUYET` | `TDKHAC` | Xuất huyết dưới da / Hematoma | `MEMO` | | false | | | | `{"CS_C1":117}` |
| `TD_VT_VITRI` | `TD_VT` | Vết thương/vết mổ – Vị trí | `TEXT` | | false | | | | `{"CS_C1":118}` |
| `TD_VT_TINHTRANG` | `TD_VT` | Vết thương/vết mổ – Tình trạng | `TEXT` | | false | | | | `{"CS_C1":119}` |
| `TD_LOET_VITRI` | `TD_LOET` | Theo dõi loét – Vị trí | `TEXT` | | false | | | | `{"CS_C1":120}` |
| `TD_LOET_TINHTRANG` | `TD_LOET` | Theo dõi loét – Tình trạng | `TEXT` | | false | | | | `{"CS_C1":121}` |
| `TD_NKQ` | `TDKHAC` | NKQ – Tình trạng | `TEXT` | | false | | | | `{"CS_C1":122}` |
| `TD_SONDEDD` | `TDKHAC` | Sonde DD – Tình trạng | `TEXT` | | false | | | | `{"CS_C1":123}` |
| `TD_SONDETIEU` | `TDKHAC` | Sonde tiểu – Tình trạng | `TEXT` | | false | | | | `{"CS_C1":124}` |
| `TD_KHAC` | `TDKHAC` | Theo dõi khác | `MEMO` | | false | | | | `{"CS_C1":125,"CS_C23":117}` |
| `CT_DIEUDUONG` | `CANTHIEP` | Can thiệp điều dưỡng | `MEMO` | | false | | | | `{"CS_C1":130,"CS_C23":130}` |
| `CT_BANGIAO` | `CANTHIEP` | Bàn giao | `MEMO` | | false | | | | `{"CS_C23":131}` |

**Mục tiêu lưu trữ:** Mỗi dòng = 1 dòng nhập liệu. `maso` là key trong JSONB `giatri`. `apdung ? maloai` + `(apdung->>maloai)::int` quyết định dòng nào xuất hiện và thứ tự. `kieunhap` quyết định editor. `gt_min`/`gt_max` cho validate.

### 2.6 BẢNG 03 `cs_dm_giatri` — Danh mục giá trị (trích dẫn)

| type | maso | diengiai | thuoctinh | thutu |
|---|---|---|---|---|
| `LOAIPHIEU` | `CS_C1` | Phiếu theo dõi và chăm sóc Cấp 1 | `{"ms":"37/BV2","socot_in":9,"layout":"C1"}` | 1 |
| `LOAIPHIEU` | `CS_C23` | Phiếu theo dõi và chăm sóc (Cấp 2-3) | `{"ms":"38/BV2","socot_in":4,"layout":"C23"}` | 2 |
| `PCCS` | `1` | Cấp I | | 1 |
| `PCCS` | `2` | Cấp II | | 2 |
| `PCCS` | `3` | Cấp III | | 3 |
| `AVPU` | `TINHTAO` | Tỉnh táo | `{"avpu":"A"}` | 1 |
| `AVPU` | `DAPUNG_LOINOI` | Đáp ứng lời nói | `{"avpu":"V"}` | 2 |
| `AVPU` | `DAPUNG_DAU` | Đáp ứng đau | `{"avpu":"P"}` | 3 |
| `AVPU` | `KHONG_DAPUNG` | Không đáp ứng | `{"avpu":"U"}` | 4 |
| `DANIEM` | `HONG` | Hồng | | 1 |
| `DANIEM` | `NHOT` | Nhợt | | 2 |
| `DANIEM` | `TIM` | Tím | | 3 |
| `OXY` | `1` | Canula | | 1 |
| `OXY` | `2` | Mask | | 2 |
| `OXY` | `3` | HFNC | | 3 |
| `OXY` | `4` | Bóp bóng | | 4 |
| `CHEDOAN` | `CHAO` | Cháo | | 1 |
| `CHEDOAN` | `SUA` | Sữa | | 2 |
| `CHEDOAN` | `SUP` | Súp | | 3 |
| `CHEDOAN` | `BOT` | Bột | | 4 |
| `CHEDOAN` | `NUOC` | Nước | | 5 |
| `BRADEN` | `KHONG` | Không nguy cơ | `{"diem_tu":19,"diem_den":23}` | 1 |
| `BRADEN` | `THAP` | Nguy cơ thấp | `{"diem_tu":15,"diem_den":18}` | 2 |
| `MORSE` | `THAP` | Nguy cơ thấp | `{"diem_tu":0,"diem_den":24}` | 1 |
| `MORSE` | `TB` | Nguy cơ trung bình | `{"diem_tu":25,"diem_den":44}` | 2 |
| `MORSE` | `CAO` | Nguy cơ cao | `{"diem_tu":45}` | 3 |
| `NHOMMAHOA` | `T` | Thực hiện thuốc theo chỉ định | `{"thutu":1}` | 1 |
| `NHOMMAHOA` | `XN` | Thực hiện chỉ định xét nghiệm | `{"thutu":2}` | 2 |
| `NHOMMAHOA` | `CLS` | Thực hiện chỉ định cận lâm sàng | `{"thutu":3}` | 3 |
| `NHOMMAHOA` | `C` | Chăm sóc điều dưỡng | `{"thutu":4}` | 4 |
| `NHOMMAHOA` | `TV` | Tư vấn, giáo dục sức khỏe | `{"thutu":5}` | 5 |
| `CHANDOANDD` | `HH` | Ho không hiệu quả liên quan đến yếu cơ hô hấp | `{"muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}` | 1 |

**Mục tiêu lưu trữ:** Nạp dropdown/lookup cho editor theo `type`. Render mã → diễn giải trong report. `LOAIPHIEU` lưu cấu hình MS/socot_in/layout. `NHOMMAHOA` cung cấp nhãn nhóm cho khối mã hóa.

### 2.7 BẢNG 04 `cs_dm_mahoa` — Danh mục mã hóa

| nhom | maso | diengiai | lienthong |
|---|---|---|---|
| `T` | `1` | Thực hiện y lệnh thuốc uống | `{"BYT":"T.01"}` |
| `T` | `2` | Thực hiện y lệnh thuốc tiêm | `{"BYT":"T.02"}` |
| `T` | `3` | Truyền dịch | `{"BYT":"T.03"}` |
| `T` | `5` | Đặt hậu môn | `{}` |
| `T` | `6` | Thực hiện thuốc truyền | `{}` |
| `CLS` | `1` | Xét nghiệm huyết học | `{}` |
| `CLS` | `2` | Sinh hóa máu | `{}` |
| `CLS` | `3` | Đường huyết mao mạch | `{}` |
| `CLS` | `4` | Nước tiểu | `{}` |
| `CLS` | `6` | Siêu âm | `{}` |
| `CLS` | `7` | Xquang | `{}` |
| `CLS` | `12` | Xét nghiệm khác | `{}` |
| `C` | `C2` | Đo dấu hiệu sinh tồn | `{"BYT":"CS.02","SNOMED":"61746007"}` |
| `C` | `C3` | Báo BS khám | `{"BYT":"CS.03"}` |
| `C` | `C7` | Cho NB nằm tư thế thích hợp | `{}` |
| `C` | `C13` | Theo dõi hô hấp | `{}` |
| `C` | `C121` | Theo dõi tình trạng NB | `{}` |
| `TV` | `1` | Nội quy của BV, khoa điều trị, chế độ BHYT | `{}` |
| `TV` | `2` | Phổ biến các DV hiện có tại BV | `{}` |
| `TV` | `3` | Các vấn đề ATNB: đề phòng té ngã, loét, nhiễm khuẩn BV | `{}` |
| `TV` | `4` | NB, người nhà phối hợp NVYT theo dõi tình trạng | `{}` |
| `TV` | `5` | Giải thích, trấn an tinh thần NB, người nhà | `{}` |
| `TV` | `6` | Vệ sinh cá nhân, giường bệnh sạch sẽ | `{}` |
| `TV` | `7` | Vận động, nghỉ ngơi | `{}` |
| `TV` | `8` | SD thuốc an toàn và hiệu quả | `{}` |
| `TV` | `9` | Tác dụng phụ của thuốc | `{}` |
| `TV` | `10` | Chế độ dinh dưỡng theo YL | `{}` |
| `TV` | `11` | GDSK về bệnh và cách chăm sóc | `{}` |

**Mục tiêu:** Nạp `CheckedComboBoxEdit` cho 5 dòng mã hóa cuối grid. Validate mã tồn tại. Render khối "Nội dung mã hóa" trong report. Thống kê số lượt theo nhóm.

### 2.8 BẢNG 05 `cs_phieuchamsoc` — 3 tờ của cùng 1 diễn biến

| idchamsoc | maloai | mabn | makb | maba | iddienbien | ngaychamsoc | trangthai | manvtao |
|---|---|---|---|---|---|---|---|---|
| `1000` | `CS_C23` | `63408` | `KB_DEMO_001` | `010307/26` | `88123` | `2026-03-30` | 2 (khóa) | `DD0123` |
| `1001` | `CS_C23` | `63408` | `KB_DEMO_001` | `010307/26` | `88123` | `2026-03-31` | 1 (đã ký) | `DD0123` |
| `1002` | `CS_C23` | `63408` | `KB_DEMO_001` | `010307/26` | `88123` | `2026-04-01` | 0 (nháp) | `DD0789` |

**Mục tiêu:** Cùng `iddienbien = 88123`, `toso` chạy 1 → 2 → 3 tự động. Q1 & Q5 thấy rõ. **Lưu ý:** `toso` KHÔNG lưu trong database (PLAN v3 chốt: số tờ chỉ tính runtime trong report).

**Chi tiết 3 cột jsonb của tờ `1001`:**

| Cột | Nội dung |
|---|---|
| `hanhchinh` | `{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ","ngayvaovien":"2026-03-28","phong":"Buồng 413","giuong":"H029","tenkhoa":"KHOA NỘI TỔNG HỢP","chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp","ms":"38/BV2","idbn":"63408"}` |
| `thongtinchung` | `{"co_diung":false,"tiensudiung":null,"ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát...","bangiao":null}` |
| `chandoandd` | `[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp","muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}]` |

### 2.9 BẢNG 06 `cs_phieuchamsoc_ct` — 4 cột thời điểm của tờ `1001`

**Phần khóa & metadata (Q4: chỉ `manv`, không lưu tên):**

| id | idchamsoc | thutu | ngay | gio | ma_phancap | manv |
|---|---|---|---|---|---|---|
| `5001` | `1001` | 1 | `2026-03-31` | `07:00` | `3` | `DD0123` |
| `5002` | `1001` | 2 | `2026-03-31` | `10:00` | `3` | `DD0123` |
| `5003` | `1001` | 3 | `2026-03-31` | `13:00` | `3` | `DD0123` |
| `5004` | `1001` | 4 | `2026-03-31` | `19:00` | `3` | `DD0124` |

**Cột `giatri` (jsonb) — nhìn ngang cho dễ so sánh 4 thời điểm:**

| Key trong jsonb | 5001 (07:00) | 5002 (10:00) | 5003 (13:00) | 5004 (19:00) |
|---|---|---|---|---|
| `ND_TONGQUAT` | "bé tỉnh môi hồng chi ấm..." | (như 10:00) | (như 10:00) | (như 10:00) |
| `VS_MACH` | `134` | `130` | `128` | `130` |
| `VS_NHIETDO` | `37.5` | `37` | `37` | `37` |
| `VS_NHIPTHO` | `32` | `30` | `30` | `30` |
| `VS_SPO2` | `98` | `98` | `98` | `98` |
| `VS_CANNANG` | `15` | `15` | `15` | `15` |
| `TT_DANIEM` | `"HONG"` | `"HONG"` | `"HONG"` | `"HONG"` |
| `TT_TRIGIAC` | `"TINHTAO"` | `"TINHTAO"` | `"TINHTAO"` | `"TINHTAO"` |
| `DD_CHEDOAN` | `["CHAO","SUA"]` | `["CHAO","SUA"]` | `["CHAO","SUA"]` | `["CHAO","SUA"]` |
| `TD_BRADEN` | `"KHONG"` | `"KHONG"` | `"KHONG"` | `"KHONG"` |
| `TD_MORSE` | `"THAP"` | `"THAP"` | `"THAP"` | `"THAP"` |
| `VS_HUYETAP` | (không có key) | (không có key) | (không có key) | (không có key) |

> Ô trống = **không có key trong jsonb**, không lưu `null`. 4 cột giống nhau ~90% → nút **F9 Sao chép cột trước** là bắt buộc.

**Cột `mahoa` (jsonb):**

| id | mahoa |
|---|---|
| `5001` | `{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}` |
| `5002` | (như 5001) |
| `5003` | (như 5001) |
| `5004` | (như 5001) |

### 2.10 Dữ liệu 10 cột để test tự tách tờ

Tạo 10 dòng trong `cs_phieuchamsoc_ct` cho cùng `idchamsoc`, cùng ngày, giờ: `07:00, 08:00, 09:00, 10:00, 11:00, 12:00, 13:00, 14:00, 15:00, 16:00`.

Với cấu hình `socot_in = 4`:
- Tờ 1 (runtime): cột 1-4
- Tờ 2 (runtime): cột 5-8
- Tờ 3 (runtime): cột 9-10
- **Không ghi `toso` vào BẢNG 05 hoặc BẢNG 06.** Tờ chỉ tồn tại trong kết quả preview/PDF.

---

## 3. Quy tắc tạo script

### 3.1 Nguyên tắc cột tạm (idempotent)

Mỗi script tạo bảng phải:

1. `CREATE TABLE IF NOT EXISTS` với cột tạm `_cs_init`.
2. `ALTER TABLE ... ADD COLUMN IF NOT EXISTS` từng cột.
3. Tạo index/constraint sau khi đủ cột.
4. Xóa cột tạm bằng `ALTER TABLE ... DROP COLUMN IF EXISTS _cs_init`.
5. Chạy được nhiều lần.
6. Không tự động xóa cột thật.
7. Không tự động đổi kiểu dữ liệu cột đang có.
8. Mọi thay đổi nguy hiểm phải có migration version riêng.

### 3.2 Quy tắc đặt tên

- `cs_` bắt buộc cho toàn bộ bảng mới.
- Bảng danh mục: `cs_dm_...`.
- Bảng nghiệp vụ: `cs_phieuchamsoc`, `cs_phieuchamsoc_ct`.
- Bảng log: `cs_log_...`.
- Function: `current.cs_...`.
- Index: `ix_cs_...`.
- Constraint: `ck_cs_...`, `uq_cs_...`.

### 3.3 Quy tắc seed dữ liệu

- Script seed dùng `ON CONFLICT DO NOTHING` hoặc `INSERT ... ON CONFLICT (maso) DO UPDATE` để idempotent.
- Chạy lần hai không nhân bản dữ liệu.
- Mã `maso` đã dùng làm key JSONB: **QUY TẮC CỨNG — không bao giờ đổi `maso`**. Sai thì `UPDATE ... jsonb_set` + rename hàng loạt.

### 3.4 Quy tắc index

Index partial theo `xoa = 0` để truy vấn nhanh:

```sql
CREATE INDEX IF NOT EXISTS ix_cs_phieu_lookup
ON current.cs_phieuchamsoc (mabn, makb, maba, iddienbien, ngaychamsoc DESC)
WHERE xoa = 0;

CREATE INDEX IF NOT EXISTS ix_cs_ct_lookup
ON current.cs_phieuchamsoc_ct (idchamsoc, mabn, ngay, gio, thutu)
WHERE xoa = 0;

CREATE INDEX IF NOT EXISTS ix_cs_ct_giatri
ON current.cs_phieuchamsoc_ct USING gin (giatri jsonb_path_ops)
WHERE xoa = 0;
```

### 3.5 Thứ tự điều kiện trong function

Function lọc theo thứ tự có lợi cho index:

1. `xoa = 0`
2. `mabn`
3. `makb`
4. `maba`
5. `iddienbien`
6. `ngay` hoặc `namkt/thangkt`
7. `maloai` hoặc mã chỉ tiêu

Không cast cột indexed trong điều kiện. Tính `thangkt`, `namkt` lúc ghi bằng `EXTRACT`, không tính lại trong WHERE.

---

## 4. Tạo các script theo plan

### 4.1 Cấu trúc thư mục script

```
database/
├── 000_create_schema_version.sql      -- tạo cs_schema_version
├── 001_cs_base.sql                     -- tạo 7 bảng (cs_dm_nhom, cs_dm_chitieu, cs_dm_giatri, cs_dm_mahoa, cs_phieuchamsoc, cs_phieuchamsoc_ct, cs_log_xuly)
├── 002_cs_columns.sql                  -- thêm cột bằng ADD COLUMN IF NOT EXISTS (cho migration)
├── 003_cs_constraints.sql               -- constraint, unique index
├── 004_cs_indexes.sql                   -- index partial theo xoa=0
├── 005_cs_functions.sql                -- 7 PostgreSQL functions
├── 006_cs_seed_master.sql               -- seed danh mục (nhóm, chỉ tiêu, giá trị, mã hóa)
├── 007_cs_seed_demo.sql                 -- seed bệnh nhân, đợt điều trị, nhân viên, phiếu mẫu
├── 008_cs_test_cases.sql                -- test cases cho function
└── run_all.sql                          -- chạy toàn bộ theo thứ tự
```

### 4.2 Script `000_create_schema_version.sql`

```sql
CREATE SCHEMA IF NOT EXISTS current;

CREATE TABLE IF NOT EXISTS current.cs_schema_version (
    _cs_init smallint
);

ALTER TABLE current.cs_schema_version
    ADD COLUMN IF NOT EXISTS version int NOT NULL DEFAULT 0;
ALTER TABLE current.cs_schema_version
    ADD COLUMN IF NOT EXISTS script varchar(200);
ALTER TABLE current.cs_schema_version
    ADD COLUMN IF NOT EXISTS applied_at timestamp NOT NULL DEFAULT now();
ALTER TABLE current.cs_schema_version
    ADD COLUMN IF NOT EXISTS checksum varchar(100);

ALTER TABLE current.cs_schema_version DROP COLUMN IF EXISTS _cs_init;

-- Ghi version 0 nếu chưa có
INSERT INTO current.cs_schema_version (version, script)
SELECT 0, '000_create_schema_version'
WHERE NOT EXISTS (SELECT 1 FROM current.cs_schema_version WHERE version = 0);
```

### 4.3 Script `001_cs_base.sql` — Tạo 7 bảng (mẫu)

```sql
-- BẢNG 01: cs_dm_nhom
CREATE TABLE IF NOT EXISTS current.cs_dm_nhom (_cs_init smallint);

ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS id bigserial;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS maso varchar(40) NOT NULL;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS diengiai varchar(300) NOT NULL;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS maso_cha varchar(40);
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS thutu int NOT NULL DEFAULT 0;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS lienthong jsonb NOT NULL DEFAULT '{}'::jsonb;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS xoa smallint NOT NULL DEFAULT 0;
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS ngaytao timestamp NOT NULL DEFAULT now();
ALTER TABLE current.cs_dm_nhom ADD COLUMN IF NOT EXISTS manvtao varchar(30);

ALTER TABLE current.cs_dm_nhom DROP COLUMN IF EXISTS _cs_init;

COMMENT ON TABLE current.cs_dm_nhom IS 'Danh mục nhóm hiển thị (cột 1 của phiếu). Tự tham chiếu maso_cha cho nhóm nhiều cấp.';
COMMENT ON COLUMN current.cs_dm_nhom.maso IS 'Mã ổn định, KHÔNG BAO GIỜ ĐỔI (dùng trong cấu hình)';

-- BẢNG 02: cs_dm_chitieu
CREATE TABLE IF NOT EXISTS current.cs_dm_chitieu (_cs_init smallint);

ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS id bigserial;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS maso varchar(60) NOT NULL;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS manhom varchar(40) NOT NULL;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS maso_cha varchar(60);
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS diengiai varchar(500) NOT NULL;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS kieunhap varchar(20) NOT NULL;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS type_dm varchar(60);
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS chon_nhieu boolean NOT NULL DEFAULT false;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS donvi varchar(50);
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS gt_min numeric(14,4);
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS gt_max numeric(14,4);
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS batbuoc boolean NOT NULL DEFAULT false;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS congthuc text;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS apdung jsonb NOT NULL DEFAULT '{}'::jsonb;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS lienthong jsonb NOT NULL DEFAULT '{}'::jsonb;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS xoa smallint NOT NULL DEFAULT 0;
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS ngaytao timestamp NOT NULL DEFAULT now();
ALTER TABLE current.cs_dm_chitieu ADD COLUMN IF NOT EXISTS manvtao varchar(30);

ALTER TABLE current.cs_dm_chitieu DROP COLUMN IF EXISTS _cs_init;

COMMENT ON TABLE current.cs_dm_chitieu IS 'Mỗi dòng = 1 dòng nhập liệu của phiếu. maso là key trong JSONB giatri.';
COMMENT ON COLUMN current.cs_dm_chitieu.maso IS 'Mã ổn định, là key trong JSONB giatri — KHÔNG BAO GIỜ ĐỔI';
COMMENT ON COLUMN current.cs_dm_chitieu.apdung IS 'VD {"CS_C1":20,"CS_C23":20} — key=loại phiếu, value=thứ tự hiển thị';

-- (Tương tự cho BẢNG 03, 04, 05, 06, 07 — xem full script trong database/001_cs_base.sql)
```

> **Xem script đầy đủ trong file:** `database/001_cs_base.sql`

### 4.4 Script `005_cs_functions.sql` — 7 PostgreSQL functions

Các function bắt buộc phải có:

| Function | Vai trò | Input | Output |
|---|---|---|---|
| `cs_get_cauhinh(maloai)` | Metadata dựng form + report | `varchar` | `jsonb` |
| `cs_luu_phieuchamsoc(payload, mode, manv)` | 1 cửa ghi duy nhất, atomic, validate | `jsonb, varchar, varchar` | `bigint` (idchamsoc) |
| `cs_ds_phieuchamsoc(mabn, makb, maba, iddienbien, tungay, denngay, maloai)` | Danh sách phiếu | 7 tham số | `TABLE` |
| `cs_get_phieuchamsoc(idchamsoc)` | 1 jsonb đủ dựng lại form + report | `bigint` | `jsonb` |
| `cs_lock_phieu(idchamsoc, manv)` | Khóa phiếu | `bigint, varchar` | `boolean` |
| `cs_unlock_phieu(idchamsoc, manv)` | Mở khóa | `bigint, varchar` | `boolean` |
| `cs_delete_soft_phieu(idchamsoc, manv, lydo)` | Xóa mềm | `bigint, varchar, text` | `boolean` |

**Function báo cáo:**

| Function | Vai trò |
|---|---|
| `cs_rpt_ds_phieu(tungay, denngay, mabn, makhoa, maloai)` | Danh sách phiếu theo ngày |
| `cs_rpt_soluong_mahoa(tungay, denngay, nhommahoa)` | Số lượt mã hóa theo nhóm |
| `cs_rpt_chisanhhieu(tungay, denngay, mabn, machitieu)` | Bảng chỉ số sinh tồn theo thời điểm |
| `cs_rpt_audit(tungay, denngay, idchamsoc, manv)` | Lịch sử thao tác |

### 4.5 Mẫu function `cs_get_cauhinh` (lấy cấu hình dựng form/report)

```sql
CREATE OR REPLACE FUNCTION current.cs_get_cauhinh(p_maloai varchar)
RETURNS jsonb LANGUAGE sql STABLE AS $$
SELECT jsonb_build_object(
  'loaiphieu', (SELECT jsonb_build_object('maso',g.maso,'diengiai',g.diengiai) || g.thuoctinh
               FROM current.cs_dm_giatri g WHERE g.type='LOAIPHIEU' AND g.maso=p_maloai AND g.xoa=0),
  'chitieu', (SELECT coalesce(jsonb_agg(jsonb_build_object(
                'maso',c.maso,'diengiai',c.diengiai,
                'manhom',c.manhom,'tennhom',n.diengiai,
                'kieunhap',c.kieunhap,'type_dm',c.type_dm,'chon_nhieu',c.chon_nhieu,
                'donvi',c.donvi,'gt_min',c.gt_min,'gt_max',c.gt_max,
                'batbuoc',c.batbuoc,'congthuc',c.congthuc,
                'thutu',(c.apdung->>p_maloai)::int)
              ORDER BY (c.apdung->>p_maloai)::int),'[]'::jsonb)
             FROM current.cs_dm_chitieu c
             JOIN current.cs_dm_nhom n ON n.maso = c.manhom AND n.xoa=0
             WHERE c.xoa=0 AND c.apdung ? p_maloai),
  'giatri', (SELECT coalesce(jsonb_object_agg(t.type, t.ds),'{}'::jsonb) FROM (
              SELECT g.type, jsonb_agg(jsonb_build_object('maso',g.maso,'diengiai',g.diengiai)
                                       ORDER BY g.thutu) AS ds
              FROM current.cs_dm_giatri g WHERE g.xoa=0 GROUP BY g.type) t),
  'mahoa', (SELECT coalesce(jsonb_object_agg(t.nhom, t.ds),'{}'::jsonb) FROM (
              SELECT m.nhom, jsonb_agg(jsonb_build_object('maso',m.maso,'diengiai',m.diengiai)
                                       ORDER BY m.thutu) AS ds
              FROM current.cs_dm_mahoa m WHERE m.xoa=0 GROUP BY m.nhom) t)
);
$$;
```

### 4.6 Mẫu function `cs_luu_phieuchamsoc` (lưu — 1 cửa duy nhất)

```sql
CREATE OR REPLACE FUNCTION current.cs_luu_phieuchamsoc(
    p_payload jsonb, p_mode varchar, p_manv varchar)
RETURNS bigint LANGUAGE plpgsql AS $$
DECLARE
    v_id bigint := nullif(p_payload->>'idchamsoc','')::bigint;
    v_mabn varchar := p_payload->>'mabn';
    v_maloai varchar := p_payload->>'maloai';
    v_iddienbien bigint := nullif(p_payload->>'iddienbien','')::bigint;
    v_trangthai smallint;
    v_cot jsonb;
    v_idcot bigint;
BEGIN
    -- 1. Kiểm tra mode hợp lệ
    IF p_mode NOT IN ('INSERT','UPDATE','SAVE','LOCK','UNLOCK','DELETE_SOFT','UPDATE_HEADER') THEN
        RAISE EXCEPTION 'Mode không hợp lệ: %', p_mode;
    END IF;

    -- 2. Kiểm tra mã BN, loại phiếu
    IF v_mabn IS NULL OR v_maloai IS NULL THEN
        RAISE EXCEPTION 'Thiếu mabn hoặc maloai';
    END IF;

    -- 3. Xử lý theo mode
    IF p_mode IN ('LOCK','UNLOCK','DELETE_SOFT') THEN
        -- Xem function đầy đủ trong database/005_cs_functions.sql
        RETURN v_id;
    END IF;

    -- 4. INSERT hoặc UPDATE header
    IF v_id IS NULL OR p_mode = 'INSERT' THEN
        INSERT INTO current.cs_phieuchamsoc
          (mabn, makb, maba, iddienbien, maloai, ngaychamsoc,
           hanhchinh, thongtinchung, chandoandd, manvtao, trangthai,
           thangkt, namkt)
        VALUES (v_mabn, p_payload->>'makb', p_payload->>'maba', v_iddienbien, v_maloai,
           (p_payload->>'ngaychamsoc')::date,
           coalesce(p_payload->'hanhchinh','{}'::jsonb),
           coalesce(p_payload->'thongtinchung','{}'::jsonb),
           coalesce(p_payload->'chandoandd','[]'::jsonb),
           p_manv, 0,
           EXTRACT(MONTH FROM (p_payload->>'ngaychamsoc')::date)::smallint,
           EXTRACT(YEAR FROM (p_payload->>'ngaychamsoc')::date)::smallint)
        RETURNING idchamsoc INTO v_id;
    ELSE
        -- FOR UPDATE, kiểm tra trạng thái
        SELECT trangthai INTO v_trangthai FROM current.cs_phieuchamsoc
        WHERE idchamsoc = v_id AND xoa = 0 FOR UPDATE;
        IF v_trangthai IS NULL THEN RAISE EXCEPTION 'Không tìm thấy phiếu %', v_id; END IF;
        IF v_trangthai = 3 THEN RAISE EXCEPTION 'Phiếu % đã khóa, không sửa được', v_id; END IF;

        UPDATE current.cs_phieuchamsoc SET
          hanhchinh = coalesce(p_payload->'hanhchinh','{}'::jsonb),
          thongtinchung = coalesce(p_payload->'thongtinchung','{}'::jsonb),
          chandoandd = coalesce(p_payload->'chandoandd','[]'::jsonb),
          ngaysua = now(), nguoisua = p_manv
        WHERE idchamsoc = v_id;

        -- Xóa chi tiết cũ, ghi lại (transaction)
        DELETE FROM current.cs_phieuchamsoc_ct WHERE idchamsoc = v_id;
    END IF;

    -- 5. Ghi cột thời điểm + chi tiết
    FOR v_cot IN SELECT * FROM jsonb_array_elements(coalesce(p_payload->'cot','[]'::jsonb))
    LOOP
        INSERT INTO current.cs_phieuchamsoc_ct
          (idchamsoc, mabn, makb, maba, iddienbien, thutu, ngay, gio,
           manv, tennv_snapshot, ma_phancap, giatri, mahoa,
           thangkt, namkt)
        VALUES (v_id, v_mabn, p_payload->>'makb', p_payload->>'maba', v_iddienbien,
           (v_cot->>'thutu')::smallint,
           coalesce((v_cot->>'ngay')::date, (p_payload->>'ngaychamsoc')::date),
           (v_cot->>'gio')::time,
           v_cot->>'manv',
           (SELECT btrim(coalesce(nv.holot,'') || ' ' || coalesce(nv.ten,''))
              FROM current.dmnhanvien nv WHERE nv.manv = v_cot->>'manv'),
           v_cot->>'ma_phancap',
           coalesce(v_cot->'giatri','{}'::jsonb),
           coalesce(v_cot->'mahoa','{}'::jsonb),
           EXTRACT(MONTH FROM coalesce((v_cot->>'ngay')::date, (p_payload->>'ngaychamsoc')::date))::smallint,
           EXTRACT(YEAR FROM coalesce((v_cot->>'ngay')::date, (p_payload->>'ngaychamsoc')::date))::smallint)
        RETURNING id INTO v_idcot;
    END LOOP;

    -- 6. Validate min/max
    PERFORM 1 FROM current.cs_phieuchamsoc_ct ct
      JOIN current.cs_dm_chitieu dm ON dm.maso = ct.giatri->>key  -- (xem full)
     WHERE ct.idchamsoc = v_id;
    IF FOUND THEN RAISE EXCEPTION 'Có giá trị ngoài khoảng cho phép'; END IF;

    -- 7. Ghi log
    INSERT INTO current.cs_log_xuly (idchamsoc, hanhdong, buoc, payload, ketqua, manv)
    VALUES (v_id, p_mode, 'FUNCTION', p_payload, 'SUCCESS', p_manv);

    RETURN v_id;
END;
$$;
```

> **Xem script đầy đủ trong file:** `database/005_cs_functions.sql`

### 4.7 Script `006_cs_seed_master.sql` — Seed danh mục (mẫu)

```sql
-- Seed cs_dm_nhom (idempotent)
INSERT INTO current.cs_dm_nhom (maso, diengiai, maso_cha, thutu, lienthong) VALUES
('NHANDINH','Nhận định theo dõi',NULL,10,'{}'::jsonb),
('SINHTON','Chỉ số sinh tồn, sinh trắc',NULL,20,'{"BYT":"ST"}'::jsonb),
('TOANTHAN','Toàn thân',NULL,30,'{}'::jsonb),
('HOHAP','Hô hấp',NULL,40,'{"BYT":"HH","FHIR":"respiratory"}'::jsonb),
('HOHAP_MAY','Thở máy','HOHAP',41,'{}'::jsonb),
('HOHAP_OXY','Thở oxy','HOHAP',42,'{}'::jsonb),
('TUANHOAN','Tuần hoàn',NULL,50,'{}'::jsonb),
('DINHDUONG','Dinh dưỡng',NULL,60,'{}'::jsonb),
('DANLUU','Dẫn lưu / HMNT',NULL,70,'{}'::jsonb),
('DICHVAO','Dịch vào',NULL,80,'{}'::jsonb),
('DICHRA','Dịch ra',NULL,90,'{}'::jsonb),
('COBAN','Chăm sóc cơ bản',NULL,100,'{}'::jsonb),
('TDKHAC','Theo dõi khác',NULL,110,'{}'::jsonb),
('TD_DAU','Đánh giá thang điểm đau','TDKHAC',111,'{}'::jsonb),
('TD_VT','Vết thương / vết mổ','TDKHAC',112,'{}'::jsonb),
('TD_LOET','Theo dõi loét','TDKHAC',113,'{}'::jsonb),
('CANTHIEP','Can thiệp điều dưỡng',NULL,200,'{}'::jsonb)
ON CONFLICT (maso) DO UPDATE SET
  diengiai = EXCLUDED.diengiai,
  maso_cha = EXCLUDED.maso_cha,
  thutu = EXCLUDED.thutu,
  lienthong = EXCLUDED.lienthong;

-- Seed cs_dm_chitieu (idempotent) — đầy đủ ~57 dòng theo mục 2.5
INSERT INTO current.cs_dm_chitieu (maso, manhom, diengiai, kieunhap, type_dm, chon_nhieu, donvi, gt_min, gt_max, apdung) VALUES
('VS_MACH','SINHTON','Mạch','SO',NULL,false,'lần/phút',20,250,'{"CS_C1":20,"CS_C23":20}'::jsonb),
('VS_NHIETDO','SINHTON','Nhiệt độ','SO',NULL,false,'°C',30,43,'{"CS_C1":21,"CS_C23":21}'::jsonb),
('VS_HUYETAP','SINHTON','Huyết áp','TEXT',NULL,false,'mmHg',NULL,NULL,'{"CS_C1":22,"CS_C23":22}'::jsonb)
-- ... (xem đầy đủ trong database/006_cs_seed_master.sql)
ON CONFLICT (maso) DO UPDATE SET
  manhom = EXCLUDED.manhom,
  diengiai = EXCLUDED.diengiai,
  kieunhap = EXCLUDED.kieunhap,
  type_dm = EXCLUDED.type_dm,
  chon_nhieu = EXCLUDED.chon_nhieu,
  donvi = EXCLUDED.donvi,
  gt_min = EXCLUDED.gt_min,
  gt_max = EXCLUDED.gt_max,
  apdung = EXCLUDED.apdung;
```

> **Xem script đầy đủ trong file:** `database/006_cs_seed_master.sql`

### 4.8 Script `007_cs_seed_demo.sql` — Seed dữ liệu demo (mẫu)

```sql
-- Bệnh nhân demo (chỉ khi chưa có)
INSERT INTO current.dmbenhnhan (mabn, hoten, ngaysinh, gioitinh)
SELECT '63408','Trịnh Ngọc Linh Đan','2023-05-27','Nữ'
WHERE NOT EXISTS (SELECT 1 FROM current.dmbenhnhan WHERE mabn='63408');

-- Đợt điều trị demo
INSERT INTO current.qtdieutri (mabn, makb, maba, iddienbien, makhoa, tenkhoa, phong, giuong, ngayvaovien, chandoan)
SELECT '63408','KB_DEMO_001','010307/26',88123,'NTH','KHOA NỘI TỔNG HỢP','Buồng 413','H029','2026-03-28','[J06.9] Nhiễm trùng đường hô hấp trên cấp'
WHERE NOT EXISTS (SELECT 1 FROM current.qtdieutri WHERE mabn='63408' AND maba='010307/26');

-- Nhân viên demo (có hocham)
INSERT INTO current.dmnhanvien (manv, holot, ten, taikhoan, hocham)
SELECT 'DD0123','Nguyễn Dương Hồng','Như','nhunhu','CN ĐD'
WHERE NOT EXISTS (SELECT 1 FROM current.dmnhanvien WHERE manv='DD0123');

-- Phiếu mẫu (tờ 1001 — Cấp 2-3, 4 cột)
INSERT INTO current.cs_phieuchamsoc
  (idchamsoc, maloai, mabn, makb, maba, iddienbien, ngaychamsoc,
   hanhchinh, thongtinchung, chandoandd, manvtao, trangthai, thangkt, namkt)
VALUES (1001,'CS_C23','63408','KB_DEMO_001','010307/26',88123,'2026-03-31',
  '{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ",
    "phong":"Buồng 413","giuong":"H029","tenkhoa":"KHOA NỘI TỔNG HỢP",
    "chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp","ms":"38/BV2","idbn":"63408"}'::jsonb,
  '{"co_diung":false,"ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát..."}'::jsonb,
  '[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp",
    "muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}]'::jsonb,
  'DD0123', 1, 3, 2026)
ON CONFLICT (idchamsoc) DO NOTHING;

-- 4 cột thời điểm
INSERT INTO current.cs_phieuchamsoc_ct
  (idchamsoc, mabn, makb, maba, iddienbien, thutu, ngay, gio, ma_phancap, manv, giatri, mahoa, thangkt, namkt)
VALUES
(1001,'63408','KB_DEMO_001','010307/26',88123,1,'2026-03-31','07:00','3','DD0123',
  '{"ND_TONGQUAT":"bé tỉnh môi hồng chi ấm thở đều...","VS_MACH":134,"VS_NHIETDO":37.5,"VS_SPO2":98,"TT_DANIEM":"HONG","DD_CHEDOAN":["CHAO","SUA"],"TD_BRADEN":"KHONG","TD_MORSE":"THAP"}'::jsonb,
  '{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}'::jsonb,
  3, 2026)
ON CONFLICT DO NOTHING;
-- ... (xem đầy đủ trong database/007_cs_seed_demo.sql)
```

> **Xem script đầy đủ trong file:** `database/007_cs_seed_demo.sql`

### 4.9 Validate trong `cs_luu_phieuchamsoc` (cái mà jsonb làm mất, phải bù lại)

```sql
-- 1. Key lạ: mã chỉ tiêu không tồn tại trong cs_dm_chitieu
PERFORM 1 FROM jsonb_object_keys(v_giatri) k
 WHERE k NOT IN (SELECT maso FROM current.cs_dm_chitieu WHERE xoa=0);
IF FOUND THEN RAISE EXCEPTION 'Chỉ tiêu không tồn tại trong danh mục'; END IF;

-- 2. Ngoài khoảng min/max
PERFORM 1 FROM jsonb_each(v_giatri) e
  JOIN current.cs_dm_chitieu c ON c.maso = e.key AND c.xoa=0
 WHERE c.kieunhap = 'SO' AND jsonb_typeof(e.value) = 'number'
   AND ( (c.gt_min IS NOT NULL AND (e.value)::text::numeric < c.gt_min)
      OR (c.gt_max IS NOT NULL AND (e.value)::text::numeric > c.gt_max) );
IF FOUND THEN RAISE EXCEPTION 'Có giá trị ngoài khoảng cho phép'; END IF;

-- 3. Chỉ tiêu bắt buộc (nếu có batbuoc=true)
-- 4. Mã hóa không có trong cs_dm_mahoa (bỏ qua phần tử dạng {"txt":...})
-- 5. Trùng (ngay, gio) trong cùng idchamsoc
-- 6. trangthai = 3 → cấm sửa
```

### 4.10 Quy trình chạy migration

```bash
# Lần 1: tạo đủ bảng
psql -f database/run_all.sql

# Lần 2: không lỗi, không nhân bản dữ liệu
psql -f database/run_all.sql

# Test cases
psql -f database/008_cs_test_cases.sql
```

**Bằng chứng phải chứng minh:**
- Lần 1 tạo đủ bảng.
- Lần 2 không lỗi.
- Đủ cột, đủ index, đủ comment.
- Seed không bị duplicate.

---

## 5. Quy tắc mở rộng khi ráp hệ thống thật

- Không đổi `maso` đã được dùng làm key JSONB.
- Không đổi ý nghĩa `kieunhap` tùy tiện; nếu đổi, tạo version cấu hình mới.
- Không xóa cứng danh mục đang được phiếu cũ sử dụng; dùng `xoa=1`.
- Không ghi trực tiếp bảng nghiệp vụ từ WinForms.
- Không lưu `toso`; report tự sinh số tờ runtime.
- Không lưu ảnh chữ ký trong bảng phiếu; quy trình ký số riêng.
- Khi hệ thống thật có thêm trường header, bổ sung vào JSON snapshot hoặc thêm cột thật nếu cần query/index.
- Khi cần thống kê chỉ tiêu thường xuyên, thêm expression index hoặc materialized view riêng.
- Khi có loại phiếu mới, ưu tiên thêm dữ liệu cấu hình và report layout mới, không copy toàn bộ form.
