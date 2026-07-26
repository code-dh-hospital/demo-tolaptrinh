# Phiếu chăm sóc – Thiết kế lưu trữ, Form nhập liệu & Trang in

# Phiếu chăm sóc – Thiết kế lưu trữ, Form nhập liệu & Trang in
> Stack: WinForms .NET Framework 4.5 · C# 5/6 · DevExpress · PostgreSQL 11  
> Phạm vi: **Phiếu theo dõi và chăm sóc Cấp 1 (MS 37/BV2)** và **Cấp 2-3 (MS 38/BV2)**  
> Dữ liệu nền có sẵn: `current.dmbenhnhan(mabn)`, `current.qtdieutri(mabn, makb, maba)`, `current.dmnhanvien(manv, holot, ten, taikhoan)`
* * *
## 1\. Nguyên tắc thiết kế (bám 4 yêu cầu)
**1.1 Metadata-driven (không hard-code chỉ tiêu)**
Hai phiếu khác nhau ~40% số dòng, nhưng **cấu trúc giống nhau tuyệt đối**: một phiếu = nhiều _cột thời điểm_, mỗi cột = nhiều _chỉ tiêu → giá trị_. Vì vậy:
*   Danh mục chỉ tiêu (`dmphieucs_chitieu`) là **dữ liệu**, không phải cột bảng.
*   Giá trị lưu dạng **EAV dọc** (`phieuchamsoc_chitiet`): thêm/bớt/đổi thứ tự chỉ tiêu = UPDATE danh mục, **không ALTER TABLE, không sửa code, không build lại app**.
*   Form nhập và trang in đều **sinh động từ metadata** → thêm dòng mới là tự có trong cả 2 chỗ.

**1.2 Mã hóa riêng để liên thông**
Mỗi bản ghi danh mục có mã nội bộ (`ma`) + bảng mapping đa hệ thống (`dmphieucs_mapping`) để 1 mã nội bộ ánh xạ sang BYT/HL7-FHIR/LIS/HIS khác nhau mà không đụng dữ liệu nghiệp vụ. Phần "Nội dung mã hóa" ở cuối phiếu in được **sinh tự động** từ các mã thực dùng trong phiếu.

**1.3 Một cửa ghi dữ liệu**
WinForm gom **toàn bộ** phiếu (header + n cột + chi tiết + can thiệp + chẩn đoán) thành **1 JSONB duy nhất** → gọi `fn_phieucs_luu(jsonb)` → PostgreSQL lo transaction, validate, upsert. Không có INSERT/UPDATE rời rạc từ client. Lợi: atomic, dễ audit, đổi logic chỉ deploy SQL.

**1.4 Đọc dữ liệu 3 tầng**
`mabn + makb + maba` → **danh sách phiếu** → `id` → **chi tiết phiếu** (1 JSONB đủ dựng lại form/report).

* * *
## 2\. Kiến trúc luồng

```plain
[DevExpress WinForm]
  ├─ Load cấu hình:  fn_phieucs_getcauhinh(maloai) ──► metadata dòng + repository editor
  ├─ Chọn BN:        current.dmbenhnhan / qtdieutri (mabn, makb, maba)
  ├─ Nhập ma trận:   dòng = chỉ tiêu, cột = thời điểm (ngày+giờ)
  ├─ LƯU:            1 object C# ──► JSON.NET ──► jsonb ──► fn_phieucs_luu()  ──► id
  ├─ TÌM:            fn_phieucs_danhsach(mabn, makb, maba, ...) ──► GridControl
  ├─ MỞ:             fn_phieucs_chitiet(id) ──► jsonb ──► bind lại form
  └─ IN:             cùng jsonb chi tiết ──► XtraReport dựng cột động ──► A4 ngang
```

Quy tắc: **client không biết SQL nghiệp vụ**. Chỉ 4 function ở trên là hợp đồng (contract) giữa app và DB.

* * *
## 3\. Kế hoạch thực hiện
### Giai đoạn 0 – Chốt danh mục (2 ngày)

| # | Việc | Output |
| ---| ---| --- |
| 0.1 | Bóc tách toàn bộ dòng của 2 phiếu, gán mã chỉ tiêu chuẩn | File Excel danh mục chỉ tiêu (xem Page "Tài liệu 2 mẫu phiếu") |
| 0.2 | Chốt bộ mã can thiệp: T (thuốc), XN, CLS, C (chăm sóc ĐD), TV (GDSK) | Bảng mã + diễn giải in ở footer |
| 0.3 | Chốt thang điểm: VIP, BRADEN, MORSE, NIPS, FLACC, FACES | Mức + nhãn + khoảng điểm |
| 0.4 | Chốt quy tắc phân tờ: Cấp 1 ≤ 9 cột/tờ, Cấp 2-3 ≤ 4 cột/tờ | Rule cho `tờ số` |

### Giai đoạn 1 – CSDL (2 ngày)
1.1 DDL 5 bảng danh mục + 5 bảng dữ liệu + index (xem Page "Thiết kế CSDL").
1.2 Seed danh mục từ Excel giai đoạn 0 (script idempotent, dùng `ON CONFLICT (ma) DO UPDATE`).
1.3 Bảng mapping liên thông + seed mã BYT nếu đã có.
### Giai đoạn 2 – Postgres functions (3 ngày)
2.1 `fn_phieucs_getcauhinh(maloai)` – trả metadata dựng form/report.
2.2 `fn_phieucs_luu(jsonb)` – validate + upsert atomic, trả `id`.
2.3 `fn_phieucs_danhsach(mabn, makb, maba, maloai, tungay, denngay)`.
2.4 `fn_phieucs_chitiet(id)` – trả 1 jsonb full.
2.5 `fn_phieucs_noidungmahoa(id)` – sinh khối "Nội dung mã hóa".
2.6 Test bằng psql với payload mẫu lấy đúng từ 2 PDF gốc.
### Giai đoạn 3 – Data layer C# (2 ngày)
3.1 Npgsql **3.2.x** (bản cuối còn hỗ trợ .NET 4.5) + Newtonsoft.Json 9.x.
3.2 `PhieuChamSocRepository`: 4 method map đúng 4 function, tham số `NpgsqlDbType.Jsonb`.
3.3 POCO: `PhieuChamSocDto` / `CotThoiDiemDto` / `ChiTietDto` / `CanThiepDto` / `ChanDoanDto`.
3.4 Không LINQ-to-DB, không EF. Chỉ [ADO.NET](http://ADO.NET) thuần cho gọn và kiểm soát được.
### Giai đoạn 4 – Form nhập liệu (5–6 ngày)
4.1 `frmPhieuChamSocList`: filter mabn/makb/maba + `GridControl` danh sách phiếu.
4.2 `frmPhieuChamSocEdit`: header (LayoutControl) + ma trận nhập.
4.3 Ma trận: `DataTable` pivot (rows = chỉ tiêu, cột `C1..Cn` = thời điểm), `GridView.CustomRowCellEdit` gán editor theo `kieudulieu` (SpinEdit / TextEdit / ComboBoxEdit / CheckedComboBoxEdit / MemoEdit).
4.4 Thêm/xóa/copy cột thời điểm (copy cột trước = 80% thao tác thực tế của điều dưỡng).
4.5 Multi-select mã can thiệp bằng `CheckedComboBoxEdit` hiển thị `C2, C3, C7`.
4.6 Validate client: min/max, bắt buộc, ngày+giờ không trùng.
4.7 Ký tên: `manv` từ `dmnhanvien.taikhoan` của user đăng nhập, hiển thị `holot + ten`.
### Giai đoạn 5 – Trang in (4 ngày)
5.1 `XtraReport` dựng `XRTable` runtime từ metadata + số cột thực tế.
5.2 2 template layout: Cấp 1 (khối I–IV) và Cấp 2-3 (khối trái + cột phải "Chẩn đoán ĐD/Mục tiêu").
5.3 Header lặp mỗi tờ: tên BV/khoa, MS, MABA, IDBN, BN, phòng/giường, chẩn đoán, tiền sử dị ứng, tờ số.
5.4 Footer tự sinh "Nội dung mã hóa" + hàng ký tên điều dưỡng theo cột.
5.5 Preview + xuất PDF, canh khớp mẫu giấy hiện hành.
### Giai đoạn 6 – Liên thông & phân quyền (2 ngày)
6.1 View/function xuất theo mã liên thông (`fn_phieucs_export_lienthong(id, 'BYT')`).
6.2 Khóa phiếu sau ký / sau xuất viện, log sửa vào `phieuchamsoc_log`.
### Giai đoạn 7 – UAT (3 ngày)
Nhập song song 1 tuần với phiếu giấy tại Khoa Nội Tổng Hợp + HSTC, đối chiếu bản in.

**Tổng: ~20–23 ngày làm việc cho 1 dev.** Đường găng là Giai đoạn 0: danh mục chốt sai thì mọi thứ phía sau đắt gấp 3.

* * *
## 4\. Quyết định kỹ thuật đã chốt (và lý do)

| Quyết định | Lý do |
| ---| --- |
| EAV dọc cho giá trị chỉ tiêu | 2 phiếu ~70 dòng, sẽ còn phiếu thứ 3, 4. Bảng ngang là ngõ cụt. |
| jsonb 1 chiều vào, jsonb 1 chiều ra | Tránh N round-trip, atomic, và WinForm/report dùng chung 1 payload. |
| Không dùng array cho mã can thiệp | Bảng con `phieuchamsoc_canthiep` để thống kê được (đếm lượt GDSK, lượt CLS...). |
| Số cột thời điểm động, không cố định 4 hay 9 | Cấp 1 thực tế 9 cột, có ca 12 cột. Cố định là tự bắn chân. |
| `ngay` lưu ở cột, không ở header | Cấp 2-3 mỗi cột 1 ngày khác nhau. Header chỉ giữ `ngaychamsoc` gợi ý. |
| PostgreSQL 11 → dùng `jsonb_to_recordset`, không dùng `JSON_TABLE` | `JSON_TABLE` chỉ có từ PG 17. |

* * *
## 5\. Rủi ro
*   **Bề rộng trang in**: Cấp 1 có 9 cột + label 2 cấp → A4 ngang sát giới hạn. Chốt sớm font 7.5–8pt và width label cố định, nếu không sẽ phải làm lại report.
*   **EAV + báo cáo thống kê**: khi cần thống kê (VD trung bình nhiệt độ theo khoa), tạo materialized view pivot các chỉ tiêu số hay dùng, refresh đêm.
*   **Chữ ký**: PDF hiện có chữ ký scan. Nếu cần ký số phải thêm bảng chữ ký ảnh theo `manv`, tính vào scope sau.
*   **.NET 4.5 + Npgsql**: bản mới không hỗ trợ; pin **Npgsql 3.2.7** và đừng nâng.

# Tài liệu 2 mẫu phiếu (Cấp 1 & Cấp 2-3)

# Tài liệu 2 mẫu phiếu
Bóc tách từ 2 bản in gốc. Đây là **nguồn sự thật** để seed danh mục `dmphieucs_chitieu`.

* * *
## A. PHIẾU THEO DÕI VÀ CHĂM SÓC CẤP 1 — MS 37/BV2
**Khoa áp dụng:** HSTC và Chống độc · **Cột thời điểm:** theo GIỜ trong 1 ngày chăm sóc, thực tế 9 cột (09:00 → 23:00) · **Mã loại:** `CS_C1`
### Vùng header

| Trường | Nguồn | Ghi chú |
| ---| ---| --- |
| Sở Y tế / Bệnh viện / Khoa | Cấu hình + `qtdieutri` | Khoa lấy theo khoa điều trị |
| Tờ số | Tính toán | Theo số cột / 9 |
| MS | Cố định | `37/BV2` |
| MABA | `qtdieutri.maba` | VD `022580/26` |
| IDBN | `dmbenhnhan.mabn` | VD `163907` |
| Họ tên NB, Ngày sinh (+ tháng tuổi), Giới tính | `dmbenhnhan` | Tháng tuổi tính runtime |
| Ngày vào viện, Phòng, Giường | `qtdieutri` |  |
| Chẩn đoán (ICD + tên) | `qtdieutri` | VD `[M30.3] Kawasaki` |
| Cân nặng (kg), BMI | Nhập | Cấp 1 để ở header |
| Ngày chăm sóc | Nhập | Mặc định hôm nay |
| Tiền sử dị ứng | Nhập | Checkbox "Chưa ghi nhận" + text "Có, ghi rõ" |

### I. NHẬN ĐỊNH, THEO DÕI (giá trị theo từng cột giờ)

| Nhóm | Chỉ tiêu | Kiểu | Đơn vị |
| ---| ---| ---| --- |
| Chỉ số sinh tồn | Mạch | số | lần/phút |
|  | Nhiệt độ | số | °C |
|  | Huyết áp | text | mmHg (dạng `90/50`) |
|  | IBP | text | mmHg |
|  | Nhịp thở | số | lần/phút |
|  | SpO2 | số | % |
| Toàn thân | Tri giác (thang AVPU) | danh mục |  |
|  | Da niêm | danh mục |  |
| Hô hấp | Thở máy – Mode/PEEP | text |  |
|  | Thở máy – FiO2 | số | % |
|  | Thở máy – NKQ/MKQ/CPAP | danh mục |  |
|  | Thở oxy – Canula/Mask/HFNC | danh mục có mã | VD `[1] Canula` |
|  | Thở oxy – Lít/phút | số | l/p |
|  | Kiểu thở | text/danh mục |  |
| Tuần hoàn | CVP | số | cmH₂O |
|  | Tính chất mạch | danh mục |  |
|  | Thời gian đổ đầy mao mạch | danh mục |  |
|  | Catheter TMTT – ngoại biên | text |  |
| Nhận định khác | Nhận định khác | memo |  |
| Dinh dưỡng | Chế độ ăn (súp, bột, cháo, sữa, nước) | danh mục nhiều lựa chọn |  |
|  | Lượng ăn/lần | text/số | ml |
| Dẫn lưu / HMNT | Loại dẫn lưu/HMNT | danh mục |  |
|  | Tình trạng | text |  |
|  | Số lượng – Màu sắc | text | ml |
| Dịch vào | Dịch truyền | memo |  |
|  | Dịch khác (ăn, uống…) | memo |  |
|  | Tổng cộng | số (tính) | ml |
| Dịch ra | Nước tiểu | text |  |
|  | Dịch khác (dẫn lưu, chất nôn…) | text |  |
|  | Tổng cộng | số (tính) | ml |
| Theo dõi khác | VIP score | thang điểm | `Độ 01`… |
|  | Thang điểm đau – NIPS (< 2 tháng) | thang điểm |  |
|  | Thang điểm đau – FLACC (2 tháng–3 tuổi) | thang điểm | `2 điểm` |
|  | Thang điểm đau – FACES (> 3 tuổi) | thang điểm |  |
|  | BRADEN (loét) | thang điểm | `Không nguy cơ` |
|  | MORSE (té ngã) | thang điểm | `Nguy cơ trung bình` |
|  | Phù (toàn thân/chi trên/chi dưới) | danh mục |  |
|  | Xuất huyết dưới da / Hematoma | memo |  |
|  | Vết thương/vết mổ – Vị trí | text |  |
|  | Vết thương/vết mổ – Tình trạng | text |  |
|  | Theo dõi loét – Vị trí | text |  |
|  | Theo dõi loét – Tình trạng | text |  |
|  | NKQ – Tình trạng | text |  |
|  | Sonde DD – Tình trạng | text |  |
|  | Sonde tiểu – Tình trạng | text |  |
|  | Theo dõi khác | memo |  |
| Vệ sinh cá nhân | Răng miệng, gội đầu… | text |  |
| Vận động – PHCN | Xoay trở, tập VTLT… | text |  |

### II. CAN THIỆP ĐIỀU DƯỠNG (mã hóa, nhiều mã/cột)

| Nhóm mã | Ví dụ thực tế |
| ---| --- |
| `T` – Thực hiện thuốc theo chỉ định | `1` Thuốc uống, `2` Thuốc tiêm, `3` Truyền dịch, `5` Đặt hậu môn, `6` Thuốc truyền + ghi chú tự do |
| `XN` – Thực hiện chỉ định xét nghiệm | text/mã |
| `CLS` – Thực hiện chỉ định cận lâm sàng | `1` Huyết học, `2` Sinh hóa máu, `3` Đường huyết mao mạch, `4` Nước tiểu, `6` Siêu âm, `7` Xquang, `12` XN khác |
| `TV` – Hướng dẫn, tư vấn GDSK | `1`…`11` (xem bảng mã ở mục C) |
| Ký tên | `manv` → `CĐ ĐD Nguyễn Thị Mỹ Ý` |

### III. LẬP KẾ HOẠCH CHĂM SÓC
Ghi chú điều dưỡng (memo, 1 giá trị/phiếu).
### IV. THEO DÕI DIỄN BIẾN
*   **Nội dung mã hóa**: sinh tự động từ các mã đã dùng.
*   **Chẩn đoán ĐD 1..n + Mục tiêu 1..n**: bảng con, VD `Chẩn đoán 1: Kawasaki thể không điển hình ngày 19`, `Chẩn đoán 2: [HH] Ho không hiệu quả liên quan đến yếu cơ hô hấp / Mục tiêu 1: NB ho tống đàm hiệu quả sau can thiệp`.

* * *
## B. PHIẾU THEO DÕI VÀ CHĂM SÓC (CẤP 2-3) — MS 38/BV2
**Khoa áp dụng:** Nội Tổng Hợp (và các khoa thường) · **Cột thời điểm:** 4 cột, mỗi cột có **Ngày + Giờ riêng** (07:00, 10:00, 13:00, 19:00) · **Mã loại:** `CS_C23`
### Khác biệt so với Cấp 1
1. Mỗi cột có **Ngày** riêng → `ngay` phải nằm ở bảng cột, không ở header.
2. Có dòng **Phân cấp chăm sóc** (`[3] Cấp III`) — mã hóa.
3. Có dòng **Nhận định theo dõi** dạng memo dài theo từng cột (nội dung chính của phiếu).
4. **Cân nặng, BMI** nằm trong khối chỉ tiêu theo cột (không ở header như Cấp 1).
5. Thêm: Giấc ngủ/nghỉ ngơi, Vệ sinh cá nhân, Tinh thần, Vận động-PHCN, Cảnh báo sớm, Bàn giao.
6. **Không có**: thở máy, CVP, IBP, dịch vào/dịch ra, dẫn lưu/HMNT, vết thương/loét chi tiết, XN.
7. Thở oxy ghi `Canula/Mask/bóp bóng` (Cấp 1 là `Canula/Mask/HFNC`).
8. Khối chẩn đoán ĐD/mục tiêu + ghi chú + nội dung mã hóa nằm ở **cột phải** thay vì cuối trang.
### Danh sách chỉ tiêu theo cột

| Nhóm | Chỉ tiêu |
| ---| --- |
| — | Phân cấp chăm sóc (mã) |
| — | Nhận định theo dõi (memo) |
| Chỉ số sinh tồn, sinh trắc | Mạch · Nhiệt độ · Huyết áp · Nhịp thở · SpO₂ · Cân nặng · BMI |
| Toàn thân | Da, niêm mạc · Tri giác |
| Hô hấp | Kiểu thở · Thở oxy Canula/Mask/bóp bóng · Lít/phút |
| Tuần hoàn | Thời gian đổ đầy mao mạch · Tính chất mạch |
| Dinh dưỡng | Chế độ ăn · Lượng ăn/lần |
| — | Giấc ngủ, nghỉ ngơi · Vệ sinh cá nhân · Tinh thần · Vận động, PHCN |
| Theo dõi khác | Cảnh báo sớm · VIP score · NIPS · FLACC · FACES · BRADEN · MORSE · Theo dõi khác |
| Can thiệp | Can thiệp điều dưỡng (memo) |
| Can thiệp | Thực hiện thuốc theo chỉ định (mã `T`) |
| Can thiệp | Thực hiện theo chỉ định CLS (mã `CLS`) |
| Can thiệp | Chăm sóc điều dưỡng (mã `C`: C2, C3, C7, C13, C121) |
| Can thiệp | Tư vấn, giáo dục sức khỏe (mã `TV`: 1→11) |
| — | Bàn giao |
| — | Tên điều dưỡng thực hiện (`manv`) |

* * *
## C. Bộ mã hóa chuẩn (seed ban đầu)
### Nhóm `C` – Chăm sóc điều dưỡng
`C2` Đo dấu hiệu sinh tồn · `C3` Báo BS khám · `C7` Cho NB nằm tư thế thích hợp · `C13` Theo dõi hô hấp · `C121` Theo dõi tình trạng NB
### Nhóm `T` – Thực hiện thuốc
`1` Thực hiện y lệnh thuốc uống · `2` Thực hiện y lệnh thuốc tiêm · `3` Truyền dịch · `5` Đặt hậu môn · `6` Thực hiện thuốc truyền
### Nhóm `CLS` – Cận lâm sàng
`1` Xét nghiệm huyết học · `2` Sinh hóa máu · `3` Đường huyết mao mạch · `4` Nước tiểu · `6` Siêu âm · `7` Xquang · `12` Xét nghiệm khác
### Nhóm `TV` – Tư vấn, GDSK
`1` Nội quy của BV, khoa điều trị, chế độ BHYT · `2` Phổ biến các DV hiện có tại BV · `3` Các vấn đề ATNB: đề phòng té ngã, loét do tì đè, nhiễm khuẩn BV · `4` NB, người nhà phối hợp NVYT theo dõi tình trạng bệnh và báo triệu chứng bất thường · `5` Giải thích, trấn an tinh thần NB, người nhà · `6` Vệ sinh cá nhân, giường bệnh sạch sẽ · `7` Vận động, nghỉ ngơi · `8` SD thuốc an toàn và hiệu quả · `9` Tác dụng phụ của thuốc · `10` Chế độ dinh dưỡng theo YL · `11` GDSK về bệnh và cách chăm sóc
### Nhóm `PCCS` – Phân cấp chăm sóc
`1` Cấp I · `2` Cấp II · `3` Cấp III
### Thang điểm

| Mã thang | Tên | Mức mẫu |
| ---| ---| --- |
| `VIP` | Viêm tĩnh mạch | Độ 00 → Độ 05 |
| `BRADEN` | Nguy cơ loét | Không nguy cơ / Nguy cơ thấp / TB / Cao / Rất cao |
| `MORSE` | Nguy cơ té ngã | Nguy cơ thấp / trung bình / cao |
| `NIPS` | Đau < 2 tháng | 0 → 7 điểm |
| `FLACC` | Đau 2 tháng–3 tuổi | 0 → 10 điểm |
| `FACES` | Đau > 3 tuổi | 0 → 10 điểm |
| `AVPU` | Tri giác | Tỉnh táo / Đáp ứng lời nói / Đáp ứng đau / Không đáp ứng |

### Chẩn đoán điều dưỡng (mẫu)
`HH` Ho không hiệu quả liên quan đến yếu cơ hô hấp → Mục tiêu: NB ho tống đàm hiệu quả sau can thiệp

* * *
## D. Ghi chú nghiệp vụ quan trọng
*   Giá trị lặp lại giữa các cột rất nhiều (`bé tỉnh môi hồng chi ấm...` copy 4 cột) → **nút "Copy cột trước"** là tính năng bắt buộc, không phải nice-to-have.
*   Nhiều ô để trống hoàn toàn (Huyết áp ở Cấp 2-3, thở máy ở BN không thở máy) → EAV chỉ lưu ô có giá trị, tiết kiệm và tự nhiên.
*   Chỉ tiêu có mã hiển thị dạng `[mã] Nhãn` (`[3] Cấp III`, `[1] Canula`) → lưu **mã**, render nhãn khi in.
*   Cùng 1 phiếu có thể nhiều điều dưỡng ký ở các cột khác nhau → `manv` thuộc **cột**, không thuộc phiếu.

# Thiết kế CSDL & Postgres Functions

# Thiết kế CSDL & Postgres Functions
Schema: `current` (đồng bộ với `dmbenhnhan`, `qtdieutri`, `dmnhanvien`).

* * *
## 1\. Nhóm bảng DANH MỤC (cấu hình, mở rộng không cần sửa code)

```sql
-- 1.1 Loại phiếu
CREATE TABLE current.dmphieucs_loai (
  maloai      varchar(20)  PRIMARY KEY,        -- CS_C1, CS_C23
  tenloai     varchar(200) NOT NULL,
  msbieumau   varchar(20),                     -- 37/BV2, 38/BV2
  socot_toida smallint     NOT NULL DEFAULT 4, -- 9 cho Cấp 1, 4 cho Cấp 2-3
  co_ngaytheocot boolean   NOT NULL DEFAULT true,
  ma_lienthong   varchar(50),
  sudung      boolean      NOT NULL DEFAULT true,
  thutu       int          NOT NULL DEFAULT 0
);

-- 1.2 Nhóm chỉ tiêu (Chỉ số sinh tồn, Toàn thân, Hô hấp...) - cho phép 2 cấp
CREATE TABLE current.dmphieucs_nhom (
  manhom     varchar(30)  PRIMARY KEY,
  tennhom    varchar(200) NOT NULL,
  manhom_cha varchar(30)  REFERENCES current.dmphieucs_nhom(manhom),
  thutu      int NOT NULL DEFAULT 0,
  sudung     boolean NOT NULL DEFAULT true
);

-- 1.3 Chỉ tiêu = 1 DÒNG của phiếu. Thêm dòng mới = INSERT ở đây.
CREATE TABLE current.dmphieucs_chitieu (
  machitieu   varchar(40)  PRIMARY KEY,        -- VD: VS_MACH, HH_KIEUTHO, TD_BRADEN
  tenchitieu  varchar(300) NOT NULL,
  manhom      varchar(30)  REFERENCES current.dmphieucs_nhom(manhom),
  kieudulieu  varchar(15)  NOT NULL,           -- NUMBER | TEXT | MEMO | LIST | MULTILIST | SCALE | BOOL | TIME
  madanhmuc   varchar(30),                     -- nguồn giá trị nếu LIST/MULTILIST
  mathang     varchar(30),                     -- mã thang điểm nếu SCALE
  donvi       varchar(30),
  giatri_min  numeric(12,3),
  giatri_max  numeric(12,3),
  batbuoc     boolean NOT NULL DEFAULT false,
  laghichuphieu boolean NOT NULL DEFAULT false,-- true = 1 giá trị/phiếu, không theo cột
  ma_lienthong varchar(50),                    -- mã dùng liên thông ngoài
  thutu       int NOT NULL DEFAULT 0,
  sudung      boolean NOT NULL DEFAULT true
);

-- 1.4 Gán chỉ tiêu vào loại phiếu (1 chỉ tiêu dùng cho nhiều phiếu)
CREATE TABLE current.dmphieucs_loai_chitieu (
  maloai    varchar(20) NOT NULL REFERENCES current.dmphieucs_loai(maloai),
  machitieu varchar(40) NOT NULL REFERENCES current.dmphieucs_chitieu(machitieu),
  thutu     int NOT NULL DEFAULT 0,
  nhandegi  varchar(300),   -- override nhãn riêng cho phiếu này
  sudung    boolean NOT NULL DEFAULT true,
  PRIMARY KEY (maloai, machitieu)
);

-- 1.5 Giá trị danh mục dùng chung (Tri giác, Da niêm, Chế độ ăn, Canula/Mask...)
CREATE TABLE current.dmphieucs_giatri (
  id        bigserial PRIMARY KEY,
  madanhmuc varchar(30)  NOT NULL,
  ma        varchar(30)  NOT NULL,
  ten       varchar(300) NOT NULL,
  ma_lienthong varchar(50),
  thutu     int NOT NULL DEFAULT 0,
  sudung    boolean NOT NULL DEFAULT true,
  UNIQUE (madanhmuc, ma)
);

-- 1.6 Thang điểm + mức
CREATE TABLE current.dmphieucs_thangdiem (
  mathang varchar(30) PRIMARY KEY,
  tenthang varchar(200) NOT NULL,
  ghichu text,
  sudung boolean NOT NULL DEFAULT true
);
CREATE TABLE current.dmphieucs_thangdiem_muc (
  id bigserial PRIMARY KEY,
  mathang varchar(30) NOT NULL REFERENCES current.dmphieucs_thangdiem(mathang),
  ma varchar(20) NOT NULL,
  ten varchar(200) NOT NULL,      -- 'Không nguy cơ', 'Độ 01', '2 điểm'
  diem_tu smallint, diem_den smallint,
  ma_lienthong varchar(50),
  thutu int NOT NULL DEFAULT 0,
  sudung boolean NOT NULL DEFAULT true,
  UNIQUE (mathang, ma)
);

-- 1.7 Danh mục can thiệp mã hóa (T / XN / CLS / C / TV / PCCS)
CREATE TABLE current.dmphieucs_canthiep (
  id bigserial PRIMARY KEY,
  manhomct varchar(15) NOT NULL,   -- T, XN, CLS, C, TV, PCCS
  ma       varchar(20) NOT NULL,   -- 1, 2, C2, C121
  noidung  text NOT NULL,
  ma_lienthong varchar(50),
  thutu int NOT NULL DEFAULT 0,
  sudung boolean NOT NULL DEFAULT true,
  UNIQUE (manhomct, ma)
);

-- 1.8 Chẩn đoán điều dưỡng + mục tiêu gợi ý
CREATE TABLE current.dmphieucs_chandoandd (
  ma varchar(20) PRIMARY KEY,      -- HH
  noidung text NOT NULL,
  muctieu_goiy text,
  ma_lienthong varchar(50),
  thutu int NOT NULL DEFAULT 0,
  sudung boolean NOT NULL DEFAULT true
);

-- 1.9 MAPPING LIÊN THÔNG ĐA HỆ THỐNG (yêu cầu "cấu hình mã hóa riêng")
CREATE TABLE current.dmphieucs_mapping (
  id bigserial PRIMARY KEY,
  hethong    varchar(30) NOT NULL,   -- BYT4210, HL7FHIR, LIS, HIS_CU...
  loaidoituong varchar(30) NOT NULL, -- CHITIEU, GIATRI, CANTHIEP, THANGMUC, LOAIPHIEU
  ma_noibo   varchar(60) NOT NULL,
  ma_ngoai   varchar(100) NOT NULL,
  ten_ngoai  varchar(300),
  ghichu text,
  sudung boolean NOT NULL DEFAULT true,
  UNIQUE (hethong, loaidoituong, ma_noibo)
);
```

> **Điểm cốt lõi**: muốn thêm dòng "Đường huyết mao mạch" vào phiếu Cấp 2-3 → 2 câu INSERT (`dmphieucs_chitieu` + `dmphieucs_loai_chitieu`). Form và trang in tự có ngay.
* * *
## 2\. Nhóm bảng DỮ LIỆU

```sql
-- 2.1 Phiếu (header)
CREATE TABLE current.phieuchamsoc (
  id           bigserial PRIMARY KEY,
  maloai       varchar(20) NOT NULL REFERENCES current.dmphieucs_loai(maloai),
  mabn         varchar(20) NOT NULL,
  makb         varchar(20),
  maba         varchar(30),
  makhoa       varchar(20),
  tenkhoa      varchar(200),
  phong        varchar(50),
  giuong       varchar(50),
  chandoan     text,
  tiensudiung  text,
  co_diung     boolean NOT NULL DEFAULT false,
  ngaychamsoc  date NOT NULL,
  toso         smallint NOT NULL DEFAULT 1,
  cannang      numeric(6,2),
  bmi          numeric(6,2),
  ghichu_dd    text,          -- III. Lập kế hoạch chăm sóc
  bangiao      text,
  trangthai    smallint NOT NULL DEFAULT 0,  -- 0 nháp, 1 đã ký, 2 đã khóa
  nguoitao     varchar(50), ngaytao     timestamp NOT NULL DEFAULT now(),
  nguoisua     varchar(50), ngaysua     timestamp
);
CREATE INDEX idx_pcs_mabn ON current.phieuchamsoc(mabn);
CREATE INDEX idx_pcs_lookup ON current.phieuchamsoc(mabn, makb, maba, maloai, ngaychamsoc DESC);

-- 2.2 Cột thời điểm
CREATE TABLE current.phieuchamsoc_cot (
  id      bigserial PRIMARY KEY,
  idphieu bigint NOT NULL REFERENCES current.phieuchamsoc(id) ON DELETE CASCADE,
  thutu   smallint NOT NULL,
  ngay    date NOT NULL,
  gio     time NOT NULL,
  ma_phancapcs varchar(20),                   -- [3] Cấp III
  manv    varchar(20),                        -- điều dưỡng ký cột này
  tennv_snapshot varchar(200),                -- chốt tên lúc ký, tránh đổi tên về sau
  UNIQUE (idphieu, thutu)
);

-- 2.3 Giá trị chi tiết (EAV dọc)
CREATE TABLE current.phieuchamsoc_chitiet (
  id        bigserial PRIMARY KEY,
  idphieu   bigint NOT NULL REFERENCES current.phieuchamsoc(id) ON DELETE CASCADE,
  idcot     bigint REFERENCES current.phieuchamsoc_cot(id) ON DELETE CASCADE, -- NULL = giá trị chung phiếu
  machitieu varchar(40) NOT NULL,
  giatri_so numeric(14,3),
  giatri_ma varchar(100),      -- mã danh mục / mức thang điểm
  giatri_txt text,
  UNIQUE (idphieu, idcot, machitieu)
);
CREATE INDEX idx_pcsct_phieu ON current.phieuchamsoc_chitiet(idphieu);
CREATE INDEX idx_pcsct_chitieu ON current.phieuchamsoc_chitiet(machitieu, giatri_so);

-- 2.4 Can thiệp mã hóa theo cột
CREATE TABLE current.phieuchamsoc_canthiep (
  id bigserial PRIMARY KEY,
  idphieu bigint NOT NULL REFERENCES current.phieuchamsoc(id) ON DELETE CASCADE,
  idcot   bigint NOT NULL REFERENCES current.phieuchamsoc_cot(id) ON DELETE CASCADE,
  manhomct varchar(15) NOT NULL,   -- T / XN / CLS / C / TV
  ma       varchar(20),            -- NULL nếu là nội dung tự do
  noidung_tudo text,
  thutu smallint NOT NULL DEFAULT 0
);
CREATE INDEX idx_pcsci_phieu ON current.phieuchamsoc_canthiep(idphieu, manhomct);

-- 2.5 Chẩn đoán ĐD / mục tiêu
CREATE TABLE current.phieuchamsoc_chandoan (
  id bigserial PRIMARY KEY,
  idphieu bigint NOT NULL REFERENCES current.phieuchamsoc(id) ON DELETE CASCADE,
  thutu smallint NOT NULL,
  ma_chandoan varchar(20),
  noidung_chandoan text,
  noidung_muctieu  text,
  ketqua text
);

-- 2.6 Log sửa (audit)
CREATE TABLE current.phieuchamsoc_log (
  id bigserial PRIMARY KEY,
  idphieu bigint NOT NULL,
  hanhdong varchar(20) NOT NULL,
  dulieu jsonb,
  nguoithuchien varchar(50),
  thoigian timestamp NOT NULL DEFAULT now()
);
```

* * *
## 3\. Hợp đồng JSON gửi từ WinForm

```json
{
  "id": null,
  "maloai": "CS_C23",
  "mabn": "63408",
  "makb": "KB0001",
  "maba": "010307/26",
  "makhoa": "NTH",
  "phong": "Buồng 413",
  "giuong": "H029",
  "chandoan": "[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại",
  "tiensudiung": null,
  "co_diung": false,
  "ngaychamsoc": "2026-03-31",
  "toso": 2,
  "cannang": 15,
  "bmi": 16.62,
  "ghichu_dd": "Hướng dẫn tập thở + ho có kiểm soát, Vỗ rung dẫn lưu tư thế...",
  "nguoitao": "nvhongnhu",
  "chandoandd": [
    { "thutu": 1, "ma_chandoan": "HH",
      "noidung_chandoan": "Ho không hiệu quả liên quan đến yếu cơ hô hấp",
      "noidung_muctieu": "NB ho tống đàm hiệu quả sau can thiệp" }
  ],
  "cot": [
    {
      "thutu": 1, "ngay": "2026-03-31", "gio": "07:00",
      "ma_phancapcs": "3", "manv": "DD0123",
      "chitiet": [
        { "machitieu": "VS_MACH",    "giatri_so": 134 },
        { "machitieu": "VS_NHIETDO", "giatri_so": 37.5 },
        { "machitieu": "VS_SPO2",    "giatri_so": 98 },
        { "machitieu": "TT_TRIGIAC", "giatri_ma": "TINHTAO" },
        { "machitieu": "TD_BRADEN",  "giatri_ma": "KHONGNGUYCO" },
        { "machitieu": "NHANDINH",   "giatri_txt": "bé tỉnh môi hồng chi ấm thở đều..." }
      ],
      "canthiep": [
        { "manhomct": "T",  "ma": "1" },
        { "manhomct": "C",  "ma": "C2" },
        { "manhomct": "C",  "ma": "C3" },
        { "manhomct": "TV", "ma": "1" },
        { "manhomct": "CLS","ma": null, "noidung_tudo": "Siêu âm tim cấp cứu tại giường" }
      ]
    }
  ]
}
```

* * *
## 4\. Functions (4 hợp đồng duy nhất với app)
### 4.1 Lấy cấu hình dựng form/report

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_getcauhinh(p_maloai varchar)
RETURNS jsonb LANGUAGE sql STABLE AS $$
SELECT jsonb_build_object(
  'loaiphieu', (SELECT to_jsonb(l) FROM current.dmphieucs_loai l WHERE l.maloai = p_maloai),
  'nhom', (SELECT coalesce(jsonb_agg(to_jsonb(n) ORDER BY n.thutu), '[]'::jsonb)
           FROM current.dmphieucs_nhom n WHERE n.sudung),
  'chitieu', (SELECT coalesce(jsonb_agg(jsonb_build_object(
                 'machitieu', c.machitieu,
                 'tenchitieu', coalesce(lc.nhandegi, c.tenchitieu),
                 'manhom', c.manhom, 'kieudulieu', c.kieudulieu,
                 'madanhmuc', c.madanhmuc, 'mathang', c.mathang,
                 'donvi', c.donvi, 'giatri_min', c.giatri_min, 'giatri_max', c.giatri_max,
                 'batbuoc', c.batbuoc, 'laghichuphieu', c.laghichuphieu,
                 'thutu', lc.thutu) ORDER BY lc.thutu), '[]'::jsonb)
              FROM current.dmphieucs_loai_chitieu lc
              JOIN current.dmphieucs_chitieu c ON c.machitieu = lc.machitieu AND c.sudung
              WHERE lc.maloai = p_maloai AND lc.sudung),
  'giatri', (SELECT coalesce(jsonb_agg(jsonb_build_object('madanhmuc',g.madanhmuc,'ma',g.ma,'ten',g.ten) ORDER BY g.madanhmuc,g.thutu),'[]'::jsonb)
             FROM current.dmphieucs_giatri g WHERE g.sudung),
  'thangdiem', (SELECT coalesce(jsonb_agg(jsonb_build_object('mathang',m.mathang,'ma',m.ma,'ten',m.ten) ORDER BY m.mathang,m.thutu),'[]'::jsonb)
                FROM current.dmphieucs_thangdiem_muc m WHERE m.sudung),
  'canthiep', (SELECT coalesce(jsonb_agg(jsonb_build_object('manhomct',k.manhomct,'ma',k.ma,'noidung',k.noidung) ORDER BY k.manhomct,k.thutu),'[]'::jsonb)
               FROM current.dmphieucs_canthiep k WHERE k.sudung),
  'chandoandd', (SELECT coalesce(jsonb_agg(to_jsonb(d) ORDER BY d.thutu),'[]'::jsonb)
                 FROM current.dmphieucs_chandoandd d WHERE d.sudung)
);
$$;
```

### 4.2 LƯU – 1 cửa duy nhất

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_luu(p_data jsonb)
RETURNS bigint LANGUAGE plpgsql AS $$
DECLARE
  v_id      bigint := nullif(p_data->>'id','')::bigint;
  v_user    varchar(50) := p_data->>'nguoitao';
  v_cot     jsonb;
  v_idcot   bigint;
  v_ct      jsonb;
  v_trangthai smallint;
BEGIN
  IF (p_data->>'mabn') IS NULL OR (p_data->>'maloai') IS NULL THEN
    RAISE EXCEPTION 'Thiếu mabn hoặc maloai';
  END IF;

  IF v_id IS NULL THEN
    INSERT INTO current.phieuchamsoc
      (maloai, mabn, makb, maba, makhoa, tenkhoa, phong, giuong, chandoan,
       tiensudiung, co_diung, ngaychamsoc, toso, cannang, bmi, ghichu_dd, bangiao, nguoitao)
    VALUES (p_data->>'maloai', p_data->>'mabn', p_data->>'makb', p_data->>'maba',
       p_data->>'makhoa', p_data->>'tenkhoa', p_data->>'phong', p_data->>'giuong',
       p_data->>'chandoan', p_data->>'tiensudiung',
       coalesce((p_data->>'co_diung')::boolean,false),
       (p_data->>'ngaychamsoc')::date, coalesce((p_data->>'toso')::smallint,1),
       nullif(p_data->>'cannang','')::numeric, nullif(p_data->>'bmi','')::numeric,
       p_data->>'ghichu_dd', p_data->>'bangiao', v_user)
    RETURNING id INTO v_id;
  ELSE
    SELECT trangthai INTO v_trangthai FROM current.phieuchamsoc WHERE id = v_id FOR UPDATE;
    IF v_trangthai IS NULL THEN RAISE EXCEPTION 'Không tìm thấy phiếu %', v_id; END IF;
    IF v_trangthai = 2 THEN RAISE EXCEPTION 'Phiếu % đã khóa, không sửa được', v_id; END IF;

    UPDATE current.phieuchamsoc SET
      makhoa = p_data->>'makhoa', tenkhoa = p_data->>'tenkhoa',
      phong = p_data->>'phong', giuong = p_data->>'giuong',
      chandoan = p_data->>'chandoan', tiensudiung = p_data->>'tiensudiung',
      co_diung = coalesce((p_data->>'co_diung')::boolean,false),
      ngaychamsoc = (p_data->>'ngaychamsoc')::date,
      toso = coalesce((p_data->>'toso')::smallint,1),
      cannang = nullif(p_data->>'cannang','')::numeric,
      bmi = nullif(p_data->>'bmi','')::numeric,
      ghichu_dd = p_data->>'ghichu_dd', bangiao = p_data->>'bangiao',
      nguoisua = v_user, ngaysua = now()
    WHERE id = v_id;

    -- ghi lại toàn bộ phần con: đơn giản, an toàn, đủ nhanh ở kích cỡ 1 phiếu
    DELETE FROM current.phieuchamsoc_canthiep WHERE idphieu = v_id;
    DELETE FROM current.phieuchamsoc_chitiet  WHERE idphieu = v_id;
    DELETE FROM current.phieuchamsoc_chandoan WHERE idphieu = v_id;
    DELETE FROM current.phieuchamsoc_cot      WHERE idphieu = v_id;
  END IF;

  -- Chẩn đoán ĐD
  INSERT INTO current.phieuchamsoc_chandoan (idphieu, thutu, ma_chandoan, noidung_chandoan, noidung_muctieu, ketqua)
  SELECT v_id, (x->>'thutu')::smallint, x->>'ma_chandoan',
         x->>'noidung_chandoan', x->>'noidung_muctieu', x->>'ketqua'
  FROM jsonb_array_elements(coalesce(p_data->'chandoandd','[]'::jsonb)) x;

  -- Giá trị chung của phiếu (không theo cột)
  INSERT INTO current.phieuchamsoc_chitiet (idphieu, idcot, machitieu, giatri_so, giatri_ma, giatri_txt)
  SELECT v_id, NULL, x->>'machitieu',
         nullif(x->>'giatri_so','')::numeric, x->>'giatri_ma', x->>'giatri_txt'
  FROM jsonb_array_elements(coalesce(p_data->'chitiet_chung','[]'::jsonb)) x;

  -- Cột thời điểm + chi tiết + can thiệp
  FOR v_cot IN SELECT * FROM jsonb_array_elements(coalesce(p_data->'cot','[]'::jsonb))
  LOOP
    INSERT INTO current.phieuchamsoc_cot (idphieu, thutu, ngay, gio, ma_phancapcs, manv, tennv_snapshot)
    SELECT v_id, (v_cot->>'thutu')::smallint,
           coalesce((v_cot->>'ngay')::date, (p_data->>'ngaychamsoc')::date),
           (v_cot->>'gio')::time, v_cot->>'ma_phancapcs', v_cot->>'manv',
           (SELECT btrim(coalesce(nv.holot,'') || ' ' || coalesce(nv.ten,''))
              FROM current.dmnhanvien nv WHERE nv.manv = v_cot->>'manv')
    RETURNING id INTO v_idcot;

    INSERT INTO current.phieuchamsoc_chitiet (idphieu, idcot, machitieu, giatri_so, giatri_ma, giatri_txt)
    SELECT v_id, v_idcot, x->>'machitieu',
           nullif(x->>'giatri_so','')::numeric, x->>'giatri_ma', x->>'giatri_txt'
    FROM jsonb_array_elements(coalesce(v_cot->'chitiet','[]'::jsonb)) x
    WHERE coalesce(x->>'giatri_so', x->>'giatri_ma', x->>'giatri_txt') IS NOT NULL;

    INSERT INTO current.phieuchamsoc_canthiep (idphieu, idcot, manhomct, ma, noidung_tudo, thutu)
    SELECT v_id, v_idcot, x->>'manhomct', x->>'ma', x->>'noidung_tudo',
           coalesce((x->>'thutu')::smallint, 0)
    FROM jsonb_array_elements(coalesce(v_cot->'canthiep','[]'::jsonb)) x;
  END LOOP;

  -- Validate min/max theo danh mục
  PERFORM 1 FROM current.phieuchamsoc_chitiet ct
    JOIN current.dmphieucs_chitieu dm ON dm.machitieu = ct.machitieu
   WHERE ct.idphieu = v_id AND ct.giatri_so IS NOT NULL
     AND ( (dm.giatri_min IS NOT NULL AND ct.giatri_so < dm.giatri_min)
        OR (dm.giatri_max IS NOT NULL AND ct.giatri_so > dm.giatri_max) );
  IF FOUND THEN RAISE EXCEPTION 'Có giá trị ngoài khoảng cho phép'; END IF;

  INSERT INTO current.phieuchamsoc_log (idphieu, hanhdong, dulieu, nguoithuchien)
  VALUES (v_id, CASE WHEN (p_data->>'id') IS NULL THEN 'INSERT' ELSE 'UPDATE' END, p_data, v_user);

  RETURN v_id;
END;
$$;
```

### 4.3 Danh sách phiếu theo mabn / makb / maba

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_danhsach(
  p_mabn varchar, p_makb varchar DEFAULT NULL, p_maba varchar DEFAULT NULL,
  p_maloai varchar DEFAULT NULL, p_tungay date DEFAULT NULL, p_denngay date DEFAULT NULL)
RETURNS TABLE (
  id bigint, maloai varchar, tenloai varchar, msbieumau varchar,
  ngaychamsoc date, toso smallint, socot int,
  gio_dau time, gio_cuoi time, tenkhoa varchar, phong varchar, giuong varchar,
  trangthai smallint, nguoitao varchar, ngaytao timestamp)
LANGUAGE sql STABLE AS $$
  SELECT p.id, p.maloai, l.tenloai, l.msbieumau,
         p.ngaychamsoc, p.toso,
         (SELECT count(*)::int FROM current.phieuchamsoc_cot c WHERE c.idphieu = p.id),
         (SELECT min(c.gio) FROM current.phieuchamsoc_cot c WHERE c.idphieu = p.id),
         (SELECT max(c.gio) FROM current.phieuchamsoc_cot c WHERE c.idphieu = p.id),
         p.tenkhoa, p.phong, p.giuong, p.trangthai, p.nguoitao, p.ngaytao
  FROM current.phieuchamsoc p
  JOIN current.dmphieucs_loai l ON l.maloai = p.maloai
  WHERE p.mabn = p_mabn
    AND (p_makb IS NULL OR p.makb = p_makb)
    AND (p_maba IS NULL OR p.maba = p_maba)
    AND (p_maloai IS NULL OR p.maloai = p_maloai)
    AND (p_tungay IS NULL OR p.ngaychamsoc >= p_tungay)
    AND (p_denngay IS NULL OR p.ngaychamsoc <= p_denngay)
  ORDER BY p.ngaychamsoc DESC, p.toso DESC, p.id DESC;
$$;
```

### 4.4 Chi tiết phiếu (1 jsonb dùng cho cả form và report)

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_chitiet(p_id bigint)
RETURNS jsonb LANGUAGE sql STABLE AS $$
SELECT jsonb_build_object(
  'phieu', to_jsonb(p) || jsonb_build_object(
      'tenloai', l.tenloai, 'msbieumau', l.msbieumau,
      'tenbn', bn.tenbn, 'ngaysinh', bn.ngaysinh, 'gioitinh', bn.gioitinh),
  'chandoandd', (SELECT coalesce(jsonb_agg(to_jsonb(d) ORDER BY d.thutu),'[]'::jsonb)
                 FROM current.phieuchamsoc_chandoan d WHERE d.idphieu = p.id),
  'chitiet_chung', (SELECT coalesce(jsonb_agg(to_jsonb(ct)),'[]'::jsonb)
                    FROM current.phieuchamsoc_chitiet ct WHERE ct.idphieu = p.id AND ct.idcot IS NULL),
  'cot', (SELECT coalesce(jsonb_agg(jsonb_build_object(
            'idcot', c.id, 'thutu', c.thutu, 'ngay', c.ngay, 'gio', c.gio,
            'ma_phancapcs', c.ma_phancapcs, 'manv', c.manv, 'tennv', c.tennv_snapshot,
            'chitiet', (SELECT coalesce(jsonb_agg(jsonb_build_object(
                          'machitieu', ct.machitieu,
                          'giatri_so', ct.giatri_so,
                          'giatri_ma', ct.giatri_ma,
                          'giatri_txt', ct.giatri_txt,
                          'giatri_hienthi', coalesce(
                             ct.giatri_txt,
                             (SELECT g.ten FROM current.dmphieucs_giatri g
                               JOIN current.dmphieucs_chitieu dc ON dc.machitieu = ct.machitieu
                              WHERE g.madanhmuc = dc.madanhmuc AND g.ma = ct.giatri_ma),
                             (SELECT m.ten FROM current.dmphieucs_thangdiem_muc m
                               JOIN current.dmphieucs_chitieu dc2 ON dc2.machitieu = ct.machitieu
                              WHERE m.mathang = dc2.mathang AND m.ma = ct.giatri_ma),
                             trim(trailing '.' from trim(trailing '0' from ct.giatri_so::text)))
                        )), '[]'::jsonb)
                        FROM current.phieuchamsoc_chitiet ct WHERE ct.idcot = c.id),
            'canthiep', (SELECT coalesce(jsonb_agg(jsonb_build_object(
                            'manhomct', k.manhomct, 'ma', k.ma,
                            'noidung_tudo', k.noidung_tudo) ORDER BY k.manhomct, k.thutu), '[]'::jsonb)
                         FROM current.phieuchamsoc_canthiep k WHERE k.idcot = c.id)
          ) ORDER BY c.thutu), '[]'::jsonb)
          FROM current.phieuchamsoc_cot c WHERE c.idphieu = p.id),
  'noidungmahoa', current.fn_phieucs_noidungmahoa(p.id)
)
FROM current.phieuchamsoc p
JOIN current.dmphieucs_loai l ON l.maloai = p.maloai
LEFT JOIN current.dmbenhnhan bn ON bn.mabn = p.mabn
WHERE p.id = p_id;
$$;
```

### 4.5 Sinh khối "Nội dung mã hóa" cho trang in

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_noidungmahoa(p_id bigint)
RETURNS jsonb LANGUAGE sql STABLE AS $$
  SELECT coalesce(jsonb_agg(t ORDER BY t->>'manhomct'), '[]'::jsonb)
  FROM (
    SELECT jsonb_build_object(
             'manhomct', k.manhomct,
             'tennhom', CASE k.manhomct
                          WHEN 'T'   THEN 'Thực hiện thuốc theo chỉ định'
                          WHEN 'XN'  THEN 'Thực hiện chỉ định xét nghiệm'
                          WHEN 'CLS' THEN 'Thực hiện chỉ định cận lâm sàng'
                          WHEN 'C'   THEN 'Chăm sóc điều dưỡng'
                          WHEN 'TV'  THEN 'Tư vấn, giáo dục sức khỏe'
                          ELSE k.manhomct END,
             'muc', jsonb_agg(DISTINCT jsonb_build_object('ma', k.ma, 'noidung',
                       coalesce(dm.noidung, k.noidung_tudo)))
           ) AS t
    FROM current.phieuchamsoc_canthiep k
    LEFT JOIN current.dmphieucs_canthiep dm
           ON dm.manhomct = k.manhomct AND dm.ma = k.ma
    WHERE k.idphieu = p_id
    GROUP BY k.manhomct
  ) s;
$$;
```

### 4.6 Export liên thông

```sql
CREATE OR REPLACE FUNCTION current.fn_phieucs_export_lienthong(p_id bigint, p_hethong varchar)
RETURNS jsonb LANGUAGE sql STABLE AS $$
  SELECT jsonb_agg(jsonb_build_object(
           'thutu_cot', c.thutu, 'thoidiem', (c.ngay + c.gio),
           'ma_ngoai', coalesce(mp.ma_ngoai, dm.ma_lienthong, ct.machitieu),
           'gia_tri', coalesce(ct.giatri_txt, ct.giatri_ma, ct.giatri_so::text),
           'don_vi', dm.donvi))
  FROM current.phieuchamsoc_chitiet ct
  JOIN current.phieuchamsoc_cot c ON c.id = ct.idcot
  JOIN current.dmphieucs_chitieu dm ON dm.machitieu = ct.machitieu
  LEFT JOIN current.dmphieucs_mapping mp
         ON mp.hethong = p_hethong AND mp.loaidoituong = 'CHITIEU'
        AND mp.ma_noibo = ct.machitieu AND mp.sudung
  WHERE ct.idphieu = p_id;
$$;
```

# WinForm nhập liệu & Trang in (DevExpress)

# WinForm nhập liệu & Trang in (DevExpress)
* * *
## 1\. Thư viện (bắt buộc pin version cho .NET 4.5)

| Package | Version | Lý do |
| ---| ---| --- |
| Npgsql | 3.2.7 | Bản cuối còn target `net45`. Từ 4.x trở lên yêu cầu .NET 4.6.1+ |
| Newtonsoft.Json | 9.0.1 | Ổn định trên net45 |
| DevExpress | bản đang dùng | XtraGrid, XtraLayout, XtraEditors, XtraReports |

* * *
## 2\. DTO (C# 5 – không dùng auto-property initializer)

```plain
public class PhieuChamSocDto
{
    public long? id { get; set; }
    public string maloai { get; set; }
    public string mabn { get; set; }
    public string makb { get; set; }
    public string maba { get; set; }
    public string makhoa { get; set; }
    public string tenkhoa { get; set; }
    public string phong { get; set; }
    public string giuong { get; set; }
    public string chandoan { get; set; }
    public string tiensudiung { get; set; }
    public bool co_diung { get; set; }
    public string ngaychamsoc { get; set; }   // yyyy-MM-dd
    public short toso { get; set; }
    public decimal? cannang { get; set; }
    public decimal? bmi { get; set; }
    public string ghichu_dd { get; set; }
    public string bangiao { get; set; }
    public string nguoitao { get; set; }
    public List<ChanDoanDdDto> chandoandd { get; set; }
    public List<ChiTietDto>    chitiet_chung { get; set; }
    public List<CotThoiDiemDto> cot { get; set; }

    public PhieuChamSocDto()
    {
        chandoandd    = new List<ChanDoanDdDto>();
        chitiet_chung = new List<ChiTietDto>();
        cot           = new List<CotThoiDiemDto>();
    }
}

public class CotThoiDiemDto
{
    public short thutu { get; set; }
    public string ngay { get; set; }          // yyyy-MM-dd
    public string gio { get; set; }           // HH:mm
    public string ma_phancapcs { get; set; }
    public string manv { get; set; }
    public List<ChiTietDto> chitiet { get; set; }
    public List<CanThiepDto> canthiep { get; set; }
    public CotThoiDiemDto()
    {
        chitiet  = new List<ChiTietDto>();
        canthiep = new List<CanThiepDto>();
    }
}

public class ChiTietDto
{
    public string machitieu { get; set; }
    public decimal? giatri_so { get; set; }
    public string giatri_ma { get; set; }
    public string giatri_txt { get; set; }
}

public class CanThiepDto
{
    public string manhomct { get; set; }
    public string ma { get; set; }
    public string noidung_tudo { get; set; }
    public short thutu { get; set; }
}

public class ChanDoanDdDto
{
    public short thutu { get; set; }
    public string ma_chandoan { get; set; }
    public string noidung_chandoan { get; set; }
    public string noidung_muctieu { get; set; }
    public string ketqua { get; set; }
}
```

* * *
## 3\. Repository – 4 method, đúng 4 function

```plain
public class PhieuChamSocRepository
{
    private readonly string _cs;
    public PhieuChamSocRepository(string connectionString) { _cs = connectionString; }

    public string LayCauHinh(string maloai)
    {
        using (var cn = new NpgsqlConnection(_cs))
        using (var cmd = new NpgsqlCommand("select current.fn_phieucs_getcauhinh(@p)", cn))
        {
            cmd.Parameters.AddWithValue("p", maloai);
            cn.Open();
            return Convert.ToString(cmd.ExecuteScalar());
        }
    }

    public long Luu(PhieuChamSocDto dto)
    {
        var json = JsonConvert.SerializeObject(dto,
            new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });

        using (var cn = new NpgsqlConnection(_cs))
        using (var cmd = new NpgsqlCommand("select current.fn_phieucs_luu(@p)", cn))
        {
            cmd.Parameters.Add(new NpgsqlParameter("p", NpgsqlTypes.NpgsqlDbType.Jsonb) { Value = json });
            cn.Open();
            return Convert.ToInt64(cmd.ExecuteScalar());
        }
    }

    public DataTable DanhSach(string mabn, string makb, string maba,
                              string maloai, DateTime? tuNgay, DateTime? denNgay)
    {
        using (var cn = new NpgsqlConnection(_cs))
        using (var cmd = new NpgsqlCommand(
            "select * from current.fn_phieucs_danhsach(@mabn,@makb,@maba,@maloai,@tu,@den)", cn))
        {
            cmd.Parameters.AddWithValue("mabn",  (object)mabn);
            cmd.Parameters.AddWithValue("makb",  (object)makb   ?? DBNull.Value);
            cmd.Parameters.AddWithValue("maba",  (object)maba   ?? DBNull.Value);
            cmd.Parameters.AddWithValue("maloai",(object)maloai ?? DBNull.Value);
            cmd.Parameters.AddWithValue("tu",  tuNgay.HasValue  ? (object)tuNgay.Value  : DBNull.Value);
            cmd.Parameters.AddWithValue("den", denNgay.HasValue ? (object)denNgay.Value : DBNull.Value);
            cn.Open();
            var dt = new DataTable();
            new NpgsqlDataAdapter(cmd).Fill(dt);
            return dt;
        }
    }

    public string ChiTiet(long id)
    {
        using (var cn = new NpgsqlConnection(_cs))
        using (var cmd = new NpgsqlCommand("select current.fn_phieucs_chitiet(@p)", cn))
        {
            cmd.Parameters.AddWithValue("p", id);
            cn.Open();
            return Convert.ToString(cmd.ExecuteScalar());
        }
    }
}
```

* * *
## 4\. Form danh sách – `frmPhieuChamSocList`
Layout: panel filter trên (`TextEdit mabn`, `LookUpEdit makb/maba` nạp từ `qtdieutri`, `ComboBoxEdit loại phiếu`, `DateEdit từ/đến`) + `GridControl` dưới.
*   Nhập `mabn` → nạp `qtdieutri` để chọn đợt điều trị (`makb`, `maba`) → gọi `DanhSach()`.
*   Cột grid: Ngày chăm sóc · Loại phiếu · MS · Tờ số · Số cột · Giờ đầu–cuối · Khoa · Phòng/Giường · Trạng thái · Người tạo.
*   `RowStyle`: phiếu `trangthai = 2` (đã khóa) tô xám, không cho double-click sửa, chỉ xem/in.
*   Nút: **Thêm phiếu** · **Sửa** · **Xem/In** · **Nhân bản sang ngày mới** (copy nguyên phiếu, chỉ đổi `ngay` – tiết kiệm rất nhiều thời gian nhập).

* * *
## 5\. Form nhập – `frmPhieuChamSocEdit`
### 5.1 Vùng header
`LayoutControl` với các nhóm: Bệnh nhân (readonly từ `dmbenhnhan` + `qtdieutri`) · Hành chính (khoa, phòng, giường, tờ số, ngày chăm sóc) · Chẩn đoán · Tiền sử dị ứng · Cân nặng/BMI (BMI tính tự động khi có chiều cao, cho phép override).
### 5.2 Ma trận nhập liệu (phần cốt lõi)
**Cách làm:** dùng `GridControl` với `DataTable` pivot.

```plain
DataTable cấu trúc:
  MACHITIEU (string, hidden)
  NHOM      (string, dùng để GroupBy → hiện dải nhóm "Chỉ số sinh tồn")
  TENDONG   (string, readonly, fixed left, width ~260)
  DONVI     (string, hidden, ghép vào TENDONG khi hiển thị)
  C1, C2, ... Cn  (string – 1 cột / thời điểm)
// Gán editor theo kiểu dữ liệu của DÒNG, không theo cột
gridView.CustomRowCellEdit += (s, e) =>
{
    if (e.Column.FieldName == "TENDONG") return;
    var ma  = gridView.GetRowCellValue(e.RowHandle, "MACHITIEU") as string;
    var cfg = _cauHinh.ChiTieu[ma];

    switch (cfg.kieudulieu)
    {
        case "NUMBER":    e.RepositoryItem = _riSpin[ma];      break; // min/max từ danh mục
        case "LIST":      e.RepositoryItem = _riCombo[ma];     break; // nạp từ dmphieucs_giatri
        case "SCALE":     e.RepositoryItem = _riCombo[ma];     break; // nạp từ dmphieucs_thangdiem_muc
        case "MULTILIST": e.RepositoryItem = _riCheckCombo[ma];break; // C2, C3, C7...
        case "MEMO":      e.RepositoryItem = _riMemo;          break;
        case "BOOL":      e.RepositoryItem = _riCheck;         break;
        default:          e.RepositoryItem = _riText;          break;
    }
};
```

**Cấu hình GridView:**
*   `OptionsView.ShowGroupPanel = false`, group cố định theo `NHOM`, `GroupFormat = "{1}"`.
*   `TENDONG` → `Fixed = FixedStyle.Left`, `OptionsColumn.AllowEdit = false`.
*   `RowHeight` tự giãn cho dòng MEMO: `OptionsView.RowAutoHeight = true`.
*   `OptionsSelection.MultiSelect = true`, `MultiSelectMode = CellSelect` → cho phép copy/paste khối ô kiểu Excel.

**Toolbar cột thời điểm:**

| Nút | Hành vi |
| ---| --- |
| \+ Thêm cột | Popup nhập Ngày + Giờ + Phân cấp CS + Điều dưỡng. Chặn nếu vượt `socot_toida`. |
| Copy cột trước | Clone toàn bộ giá trị cột n-1 sang cột n, chỉ đổi giờ. Tính năng dùng nhiều nhất. |
| Xóa cột | Confirm, xóa cả chi tiết + can thiệp trong bộ nhớ. |
| Sửa thông tin cột | Đổi ngày/giờ/điều dưỡng ký. |
| ← → | Đổi thứ tự cột. |

Header cột hiển thị 2 dòng: `31/03` + `07:00` (dùng `ColumnHeaderCustomDraw` hoặc `Caption` có `\r` ).
### 5.3 Vùng dưới
`XtraTabControl` 3 tab:
1. **Chẩn đoán ĐD / Mục tiêu** – `GridControl` editable, `LookUpEdit` mã từ `dmphieucs_chandoandd`, chọn mã tự đổ `noidung` + `muctieu_goiy`.
2. **Ghi chú điều dưỡng** – `MemoEdit` (III. Lập kế hoạch chăm sóc) + Bàn giao.
3. **Nội dung mã hóa (xem trước)** – readonly, render từ mã đang chọn, để điều dưỡng thấy ngay footer sẽ in ra sao.
### 5.4 Lưu

```plain
private void btnLuu_Click(object sender, EventArgs e)
{
    gridView.CloseEditor();
    gridView.UpdateCurrentRow();

    if (!ValidateForm()) return;              // batbuoc + min/max + trùng ngày-giờ
    var dto = BuildDto();                     // pivot ngược DataTable -> cot[].chitiet[]
    dto.nguoitao = SessionUser.TaiKhoan;

    try
    {
        _id = _repo.Luu(dto);                 // 1 round-trip duy nhất
        XtraMessageBox.Show("Đã lưu phiếu #" + _id);
        LoadPhieu(_id);                       // nạp lại từ DB để chốt state
    }
    catch (PostgresException ex)
    {
        XtraMessageBox.Show(ex.MessageText);  // message nghiệp vụ từ RAISE EXCEPTION
    }
}
```

Quy tắc `BuildDto()`: bỏ qua ô rỗng; `MULTILIST` tách chuỗi `"C2, C3, C7"` thành nhiều dòng `canthiep`; `NUMBER` parse bằng `CultureInfo.InvariantCulture`.

* * *
## 6\. Trang in – XtraReports
### 6.1 Chọn cách làm
Số cột thay đổi (4 → 12) nên **không thể** dùng report thiết kế cứng. Cách chốt: **XtraReport dựng** **`XRTable`** **bằng code từ metadata + số cột thực tế.**

```plain
ReportHeader (RepeatEveryPage = true)
  ├─ 3 dòng tiêu đề trái: SỞ Y TẾ / BỆNH VIỆN / KHOA
  ├─ Tiêu đề giữa: PHIẾU THEO DÕI VÀ CHĂM SÓC (CẤP …) + Tờ số
  ├─ Khối phải: MS · MABA · IDBN
  ├─ Dòng BN: Họ tên · Ngày sinh (tháng tuổi) · Giới tính · Phòng · Giường · Ngày vào viện
  └─ Chẩn đoán · Cân nặng/BMI/Ngày chăm sóc · Tiền sử dị ứng
Detail
  └─ XRTable dựng runtime:
       Cột 0: nhãn nhóm (merge dọc theo NHOM)
       Cột 1: nhãn chỉ tiêu
       Cột 2: nhãn phụ (Mode/PEEP, Lít/phút... cấp 3 nếu có)
       Cột 3..n: giá trị theo thời điểm
       Dòng cuối: ĐIỀU DƯỠNG KÝ VÀ GHI TÊN
ReportFooter
  ├─ Nội dung mã hóa (từ fn_phieucs_noidungmahoa)
  └─ Chẩn đoán ĐD / Mục tiêu
```

Riêng **Cấp 2-3**: khối "II. Chẩn đoán ĐD/Đánh giá mục tiêu + Ghi chú + Nội dung mã hóa" nằm ở **cột phải** của bảng chính → thêm 1 cột cuối rộng ~180px, merge dọc toàn bộ dòng, chứa `XRRichText`.
### 6.2 Thông số layout đã chốt

| Thông số | Giá trị |
| ---| --- |
| Khổ giấy | A4 ngang (Landscape) |
| Margin | 15mm trái/phải, 10mm trên/dưới |
| Font | Times New Roman 8pt (nhãn 8pt bold, giá trị 8pt) |
| Nhãn nhóm | 70px · Nhãn chỉ tiêu 150px · Nhãn phụ 90px |
| Cột giá trị | chia đều phần còn lại, tối thiểu 60px |
| Cấp 1 | tối đa 9 cột/tờ · Cấp 2-3 tối đa 4 cột/tờ |
| Border | `BorderSide.All`, `Borders` 1px đen |
| `WordWrap` | true trên mọi ô giá trị |

### 6.3 Code dựng bảng (rút gọn)

```plain
private XRTable BuildMatrixTable(PhieuChiTietModel m, CauHinhModel cfg)
{
    var table = new XRTable { Borders = BorderSide.All, Font = new Font("Times New Roman", 8f) };
    table.BeginInit();

    // dòng header: Ngày / Giờ
    var rowNgay = new XRTableRow();
    rowNgay.Cells.Add(NewCell("Ngày", 310, true));           // gộp 3 cột nhãn
    foreach (var c in m.Cot) rowNgay.Cells.Add(NewCell(c.Ngay.ToString("dd/MM"), 0, true));
    table.Rows.Add(rowNgay);

    var rowGio = new XRTableRow();
    rowGio.Cells.Add(NewCell("Giờ", 310, true));
    foreach (var c in m.Cot) rowGio.Cells.Add(NewCell(c.Gio.ToString(@"hh\:mm"), 0, true));
    table.Rows.Add(rowGio);

    // các dòng chỉ tiêu, theo đúng thutu trong metadata
    string nhomTruoc = null;
    foreach (var ct in cfg.ChiTieuTheoThuTu)
    {
        var row = new XRTableRow();
        row.Cells.Add(NewCell(ct.TenNhom == nhomTruoc ? "" : ct.TenNhom, 70, true));
        row.Cells.Add(NewCell(ct.TenChiTieu + (string.IsNullOrEmpty(ct.DonVi) ? "" : " (" + ct.DonVi + ")"), 240, false));
        foreach (var c in m.Cot)
            row.Cells.Add(NewCell(m.LayGiaTriHienThi(c.IdCot, ct.MaChiTieu), 0, false));
        table.Rows.Add(row);
        nhomTruoc = ct.TenNhom;
    }

    // dòng ký tên
    var rowKy = new XRTableRow { HeightF = 60 };
    rowKy.Cells.Add(NewCell("Tên điều dưỡng thực hiện", 310, false));
    foreach (var c in m.Cot) rowKy.Cells.Add(NewCell(c.TenNv, 0, true));
    table.Rows.Add(rowKy);

    table.EndInit();
    return table;
}
```

### 6.4 Phân tờ
Nếu số cột > `socot_toida`, tách thành nhiều tờ: cùng header, `Tờ số` tăng dần, mỗi tờ gánh 1 nhóm cột. Footer "Nội dung mã hóa" chỉ in **các mã xuất hiện trong tờ đó** (đúng như bản PDF gốc: tờ 2 và tờ 3 có khối mã hóa khác nhau).
### 6.5 Đầu ra
`ReportPrintTool` để preview, `report.ExportToPdf()` để lưu file/đính vào hồ sơ điện tử. Tên file: `PCS_{maba}_{maloai}_{ngaychamsoc}_To{toso}.pdf`.

* * *
## 7\. Checklist nghiệm thu
- [ ] Thêm 1 chỉ tiêu mới bằng SQL → xuất hiện đúng vị trí ở cả form và bản in, **không build lại app**.
- [ ] Nhập lại nguyên văn 2 phiếu PDF gốc → bản in khớp 100% về nội dung và bố cục.
- [ ] Cấp 1 với 9 cột vừa 1 trang A4 ngang, chữ đọc được.
- [ ] `fn_phieucs_luu` rollback sạch khi có 1 giá trị sai min/max.
- [ ] Tìm phiếu bằng `mabn` + `maba` trả về đúng và dưới 300ms.
- [ ] Phiếu đã khóa không sửa được, mọi lần sửa đều có trong `phieuchamsoc_log`.
- [ ] Đổi tên nhân viên trong `dmnhanvien` không làm đổi tên đã ký trên phiếu cũ.

# NHÁP v2 – Thiết kế 6 bảng + JSONB (chưa chốt)

# NHÁP v2 – Thiết kế 6 bảng + JSONB
> **Trạng thái: NHÁP để review.** Page v1 (Thiết kế CSDL & Functions) giữ nguyên, chưa xóa. Chốt xong page này mới thay.  
> Hướng: bám sát **bố cục trang in** (cột 1 = nhóm, cột 2 = chỉ tiêu), dùng **JSONB** để lưu giá trị theo thời điểm.
* * *
## 0\. Tóm tắt mô hình

```plain
BẢNG 01  dmcs_nhom      → cột 1 của phiếu (nhóm cha, tự tham chiếu để lên 3 cấp)
BẢNG 02  dmcs_chitieu   → cột 2 của phiếu (1 dòng phiếu), GIỮ kiểu nhập
BẢNG 03  dmcs_giatri    → danh mục giá trị chọn dùng chung, phân biệt bằng `type`
BẢNG 04  dmcs_mahoa     → danh mục mã hóa can thiệp (khối "Nội dung mã hóa")
BẢNG 05  phieuchamsoc   → idchamsoc, thông tin chung của lần diễn biến
BẢNG 06  phieuchamsoc_ct→ 1 DÒNG = 1 CỘT THỜI ĐIỂM, giá trị nằm trong jsonb
```

**3 điểm đã sửa so với ý ban đầu**
1. `kieunhap` chuyển từ BẢNG 03 → **BẢNG 02**. BẢNG 03 không trỏ ngược về BẢNG 02 nữa, chỉ gom theo `type` → tái sử dụng được (bộ `Tốt/Khá/Kém` dùng cho 4 chỉ tiêu khác nhau, khai báo 1 lần).
2. BẢNG 06 = **1 dòng / 1 thời điểm**, không phải 1 dòng / 1 giá trị. Cột trống vẫn tồn tại → bản in không mất cột. Phiếu Cấp 1 chín cột: **9 dòng** thay vì ~360 dòng.
3. Thêm BẢNG 05 làm header (loại phiếu, MS, cân nặng/BMI, tiền sử dị ứng, ghi chú ĐD, chẩn đoán ĐD, trạng thái khóa).

**3 điểm nhỏ đã sửa**
*   `lienthong_mahoa` + `lienthong_diengiai` → gộp thành **`lienthong jsonb`** để map được nhiều hệ thống cùng lúc.
*   BẢNG 01 và BẢNG 02 đều có `maso_cha` → đủ 3 cấp nhãn của Cấp 1 (`Hô hấp → Thở máy → Mode/PEEP`).
*   BẢNG 02 có **`apdung jsonb`** = `{"CS_C1":110,"CS_C23":90}` → vừa nói chỉ tiêu thuộc phiếu nào, vừa nói thứ tự trong phiếu đó. Không cần bảng nối.

* * *
## 1\. DDL
### BẢNG 01 — `current.dmcs_nhom`

```sql
CREATE TABLE current.dmcs_nhom (
  maso      varchar(20)  PRIMARY KEY,
  diengiai  varchar(200) NOT NULL,
  maso_cha  varchar(20)  REFERENCES current.dmcs_nhom(maso),
  thutu     int          NOT NULL DEFAULT 0,
  lienthong jsonb        NOT NULL DEFAULT '{}'::jsonb,
  sudung    boolean      NOT NULL DEFAULT true
);
```

### BẢNG 02 — `current.dmcs_chitieu`

```sql
CREATE TABLE current.dmcs_chitieu (
  maso       varchar(40)  PRIMARY KEY,      -- KHÔNG BAO GIỜ ĐỔI (là key trong jsonb)
  manhom     varchar(20)  NOT NULL REFERENCES current.dmcs_nhom(maso),
  maso_cha   varchar(40)  REFERENCES current.dmcs_chitieu(maso),   -- nhãn cấp 3
  diengiai   varchar(300) NOT NULL,
  kieunhap   varchar(12)  NOT NULL,   -- SO | TEXT | MEMO | DM | DM_TEXT | BOOL | TINH
  type_dm    varchar(30),             -- trỏ SANG dmcs_giatri.type khi kieunhap = DM/DM_TEXT
  chon_nhieu boolean      NOT NULL DEFAULT false,
  donvi      varchar(30),
  gt_min     numeric(12,3),
  gt_max     numeric(12,3),
  batbuoc    boolean      NOT NULL DEFAULT false,
  congthuc   text,                    -- dùng khi kieunhap = TINH, VD BMI
  apdung     jsonb        NOT NULL DEFAULT '{}'::jsonb,  -- {"CS_C1":110,"CS_C23":90}
  lienthong  jsonb        NOT NULL DEFAULT '{}'::jsonb,
  sudung     boolean      NOT NULL DEFAULT true
);
CREATE INDEX idx_chitieu_apdung ON current.dmcs_chitieu USING gin (apdung);
```

**7 kiểu nhập – hình dạng giá trị lưu trong jsonb**

| `kieunhap` | Editor DevExpress | Lưu trong `giatri` | Ví dụ |
| ---| ---| ---| --- |
| `SO` | `SpinEdit` | number | `134` |
| `TEXT` | `TextEdit` | string | `"90/50"` |
| `MEMO` | `MemoEdit` (popup) | string | `"bé tỉnh môi hồng chi ấm..."` |
| `DM` | `LookUpEdit` / `CheckedComboBoxEdit` | string hoặc array | `"TINHTAO"` · `["CHAO","SUA"]` |
| `DM_TEXT` | `ComboBoxEdit` + ô text | object | `{"ma":"1","txt":"1 l/p"}` |
| `BOOL` | `CheckEdit` | boolean | `true` |
| `TINH` | readonly | number | `16.62` (BMI tính từ cân nặng/chiều cao) |

### BẢNG 03 — `current.dmcs_giatri`

```sql
CREATE TABLE current.dmcs_giatri (
  id        bigserial PRIMARY KEY,
  type      varchar(30)  NOT NULL,   -- TRIGIAC | DANIEM | THANG_BRADEN | LOAIPHIEU | NHOMMAHOA...
  maso      varchar(30)  NOT NULL,
  diengiai  varchar(300) NOT NULL,
  thuoctinh jsonb NOT NULL DEFAULT '{}'::jsonb,  -- điểm số, MS biểu mẫu, số cột tối đa...
  lienthong jsonb NOT NULL DEFAULT '{}'::jsonb,
  thutu     int NOT NULL DEFAULT 0,
  sudung    boolean NOT NULL DEFAULT true,
  UNIQUE (type, maso)
);
```

> Loại phiếu cũng nằm ở đây (`type='LOAIPHIEU'`), phần đặc thù nhét vào `thuoctinh`. Đỡ được 1 bảng.
### BẢNG 04 — `current.dmcs_mahoa`

```sql
CREATE TABLE current.dmcs_mahoa (
  id        bigserial PRIMARY KEY,
  nhom      varchar(15) NOT NULL,   -- T | XN | CLS | C | TV | PCCS  (nhãn lấy từ B03 type='NHOMMAHOA')
  maso      varchar(20) NOT NULL,   -- 1, 2, C2, C121
  diengiai  text NOT NULL,
  lienthong jsonb NOT NULL DEFAULT '{}'::jsonb,
  thutu     int NOT NULL DEFAULT 0,
  sudung    boolean NOT NULL DEFAULT true,
  UNIQUE (nhom, maso)
);
```

### BẢNG 05 — `current.phieuchamsoc`

```sql
CREATE TABLE current.phieuchamsoc (
  idchamsoc     bigserial PRIMARY KEY,
  maloai        varchar(20) NOT NULL,          -- CS_C1 | CS_C23
  mabn          varchar(20) NOT NULL,
  makb          varchar(20),
  maba          varchar(30),
  iddienbien    bigint,                        -- Q1: từ current.qtdieutri, 1 diễn biến → N tờ
  makhoa        varchar(20),
  ngaychamsoc   date NOT NULL,                 -- Q6: ngày HÀNH CHÍNH của tờ, tách khỏi ngày cột
  toso          smallint NOT NULL DEFAULT 1,   -- Q5: HỆ THỐNG TỰ SINH, không cho nhập tay
  hanhchinh     jsonb NOT NULL DEFAULT '{}'::jsonb,  -- SNAPSHOT lúc tạo phiếu
  thongtinchung jsonb NOT NULL DEFAULT '{}'::jsonb,  -- dị ứng, ghi chú ĐD, bàn giao (KHÔNG chứa cân nặng/BMI)
  chandoandd    jsonb NOT NULL DEFAULT '[]'::jsonb,  -- chẩn đoán ĐD + mục tiêu
  manv_tao      varchar(20),                   -- Q4: CHỈ LƯU manv, không lưu ảnh chữ ký
  manv_ky       varchar(20),
  trangthai     smallint NOT NULL DEFAULT 0,   -- 0 nháp · 1 đã ký · 2 khóa
  manv_khoa     varchar(20),                   -- Q7: ai bấm khóa
  ngaykhoa      timestamp,
  manv_mokhoa   varchar(20),                   -- Q7: ai bấm mở khóa (ghi log)
  ngaymokhoa    timestamp,
  ngaytao       timestamp NOT NULL DEFAULT now(),
  nguoisua      varchar(50),
  ngaysua       timestamp
);
CREATE INDEX idx_pcs_tim ON current.phieuchamsoc (mabn, makb, maba, maloai, ngaychamsoc DESC);
CREATE INDEX idx_pcs_db  ON current.phieuchamsoc (iddienbien);
-- Q5: tờ số duy nhất trong 1 diễn biến + 1 loại phiếu
CREATE UNIQUE INDEX uq_pcs_toso ON current.phieuchamsoc (iddienbien, maloai, toso);
```

**Q5 – Sinh** **`toso`** **tự động** (đánh số liên tục trong cùng `iddienbien` + `maloai`, đúng như PDF gốc Tờ 2 → Tờ 3):

```sql
v_toso := coalesce(
  (SELECT max(toso) + 1 FROM current.phieuchamsoc
    WHERE iddienbien = v_iddienbien AND maloai = v_maloai), 1);
```

Xóa tờ giữa chừng thì **không đánh số lại** (tờ đã in ra giấy rồi). Nếu cần liền mạch → chạy `fn_cs_danhlai_toso(iddienbien, maloai)` thủ công, chỉ cho phép khi mọi tờ còn ở `trangthai = 0`.

`hanhchinh` là **snapshot**, không join lại lúc in (BN chuyển phòng/đổi chẩn đoán thì phiếu cũ vẫn đúng):

```json
{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ",
 "ngayvaovien":"2026-03-28","phong":"Buồng 413","giuong":"H029",
 "tenkhoa":"KHOA NỘI TỔNG HỢP","chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại",
 "ms":"38/BV2","idbn":"63408"}
```

`thongtinchung`:

```json
{"co_diung":false,"tiensudiung":null,
 "ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát, Vỗ rung dẫn lưu tư thế, Khuyến khích NB uống đủ nước, Hút đàm khi cần",
 "bangiao":null}
```

> **Q2 – Ghi nhận chi tiết:** cân nặng, chiều cao, BMI **luôn nằm ở BẢNG 06 theo từng cột thời điểm**, cho cả Cấp 1 lẫn Cấp 2-3. Bản in Cấp 1 hiện có ô ở header thì lấy giá trị của **cột đầu tiên trong tờ** để in ra, không lưu riêng. Một chỗ ghi, một nguồn sự thật.

`chandoandd`:

```json
[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp",
  "muctieu":"NB ho tống đàm hiệu quả sau can thiệp","ketqua":null}]
```

### BẢNG 06 — `current.phieuchamsoc_ct`

```sql
CREATE TABLE current.phieuchamsoc_ct (
  id         bigserial PRIMARY KEY,
  idchamsoc  bigint NOT NULL REFERENCES current.phieuchamsoc(idchamsoc) ON DELETE CASCADE,
  mabn       varchar(20) NOT NULL,     -- lặp lại để query thẳng không cần join
  makb       varchar(20),
  maba       varchar(30),
  iddienbien bigint,
  thutu      smallint NOT NULL,
  ngay       date NOT NULL,             -- Q6: ngày CỦA CỘT, độc lập với phieuchamsoc.ngaychamsoc
  gio        time NOT NULL,
  ma_phancap varchar(10),               -- [3] Cấp III
  manv       varchar(20),               -- Q4: CHỈ LƯU manv. Tên in ra join current.dmnhanvien
  giatri     jsonb NOT NULL DEFAULT '{}'::jsonb,  -- { machitieu : value }
  mahoa      jsonb NOT NULL DEFAULT '{}'::jsonb,  -- { nhom : [ma | {txt}] }
  UNIQUE (idchamsoc, thutu),
  UNIQUE (idchamsoc, ngay, gio)          -- chặn trùng thời điểm ngay ở DB
);
CREATE INDEX idx_ct_phieu   ON current.phieuchamsoc_ct (idchamsoc, thutu);
CREATE INDEX idx_ct_giatri  ON current.phieuchamsoc_ct USING gin (giatri);
-- index cho chỉ tiêu số hay thống kê (PG11 OK):
CREATE INDEX idx_ct_nhietdo ON current.phieuchamsoc_ct (((giatri->>'VS_NHIETDO')::numeric));
CREATE INDEX idx_ct_mach    ON current.phieuchamsoc_ct (((giatri->>'VS_MACH')::numeric));
```

* * *
## 2\. Dữ liệu mẫu
### 2.1 BẢNG 01 – Nhóm

| maso | diengiai | maso\_cha | thutu |
| ---| ---| ---| --- |
| `NHANDINH` | Nhận định theo dõi |  | 10 |
| `SINHTON` | Chỉ số sinh tồn, sinh trắc |  | 20 |
| `TOANTHAN` | Toàn thân |  | 30 |
| `HOHAP` | Hô hấp |  | 40 |
| `HOHAP_MAY` | Thở máy | `HOHAP` | 41 |
| `HOHAP_OXY` | Thở oxy | `HOHAP` | 42 |
| `TUANHOAN` | Tuần hoàn |  | 50 |
| `DINHDUONG` | Dinh dưỡng |  | 60 |
| `DANLUU` | Dẫn lưu / Hậu môn nhân tạo |  | 70 |
| `DICHVAO` | Dịch vào |  | 80 |
| `DICHRA` | Dịch ra |  | 90 |
| `COBAN` | Chăm sóc cơ bản |  | 100 |
| `TDKHAC` | Theo dõi khác |  | 110 |
| `TD_DAU` | Đánh giá thang điểm đau | `TDKHAC` | 111 |
| `TD_VT` | Vết thương / vết mổ | `TDKHAC` | 112 |
| `TD_LOET` | Theo dõi loét | `TDKHAC` | 113 |
| `TD_ONG` | Ống thông | `TDKHAC` | 114 |
| `CANTHIEP` | Can thiệp điều dưỡng |  | 200 |

```sql
INSERT INTO current.dmcs_nhom (maso, diengiai, maso_cha, thutu, lienthong) VALUES
('HOHAP','Hô hấp',NULL,40,'{"BYT":"HH","FHIR":"respiratory"}'),
('HOHAP_OXY','Thở oxy','HOHAP',42,'{}');
```

### 2.2 BẢNG 03 – Danh mục giá trị (trích)

| type | maso | diengiai | thuoctinh |
| ---| ---| ---| --- |
| `LOAIPHIEU` | `CS_C1` | Phiếu theo dõi và chăm sóc Cấp 1 | `{"ms":"37/BV2","socot_toida":9,"ngay_theo_cot":false,"layout":"C1"}` |
| `LOAIPHIEU` | `CS_C23` | Phiếu theo dõi và chăm sóc (Cấp 2-3) | `{"ms":"38/BV2","socot_toida":4,"ngay_theo_cot":true,"layout":"C23"}` |
| `TRIGIAC` | `TINHTAO` | Tỉnh táo | `{"avpu":"A"}` |
| `TRIGIAC` | `DAPUNG_LOINOI` | Đáp ứng lời nói | `{"avpu":"V"}` |
| `TRIGIAC` | `DAPUNG_DAU` | Đáp ứng đau | `{"avpu":"P"}` |
| `TRIGIAC` | `KHONG_DAPUNG` | Không đáp ứng | `{"avpu":"U"}` |
| `DANIEM` | `HONG` | Hồng |  |
| `DANIEM` | `NHOT` | Nhợt |  |
| `DANIEM` | `TIM` | Tím |  |
| `KIEUTHO` | `BT` | Bình thường |  |
| `KIEUTHO` | `NHANH_COLOM` | Thở nhanh, co lõm ngực nhẹ |  |
| `OXY` | `1` | Canula |  |
| `OXY` | `2` | Mask |  |
| `OXY` | `3` | HFNC |  |
| `OXY` | `4` | Bóp bóng |  |
| `MACH_TC` | `DEU` | Đều |  |
| `MACH_TC` | `DEURO` | Đều rõ |  |
| `CRT` | `1_2S` | Khoảng 1-2 giây | `{"giay_tu":1,"giay_den":2}` |
| `CRT` | `GT_2S` | \> 2 giây |  |
| `CHEDOAN` | `CHAO` | Cháo |  |
| `CHEDOAN` | `SUA` | Sữa |  |
| `CHEDOAN` | `SUP` | Súp |  |
| `CHEDOAN` | `BOT` | Bột |  |
| `CHEDOAN` | `NUOC` | Nước |  |
| `MUCDO3` | `TOT` | Tốt |  |
| `MUCDO3` | `KHA` | Khá |  |
| `MUCDO3` | `KEM` | Kém |  |
| `THANG_VIP` | `D0` | Độ 00 | `{"diem":0}` |
| `THANG_VIP` | `D1` | Độ 01 | `{"diem":1}` |
| `THANG_BRADEN` | `KHONG` | Không nguy cơ | `{"diem_tu":19,"diem_den":23}` |
| `THANG_BRADEN` | `THAP` | Nguy cơ thấp | `{"diem_tu":15,"diem_den":18}` |
| `THANG_MORSE` | `THAP` | Nguy cơ thấp | `{"diem_tu":0,"diem_den":24}` |
| `THANG_MORSE` | `TB` | Nguy cơ trung bình | `{"diem_tu":25,"diem_den":44}` |
| `THANG_MORSE` | `CAO` | Nguy cơ cao | `{"diem_tu":45}` |
| `PCCS` | `1` | Cấp I |  |
| `PCCS` | `2` | Cấp II |  |
| `PCCS` | `3` | Cấp III |  |
| `NHOMMAHOA` | `T` | Thực hiện thuốc theo chỉ định | `{"thutu":1}` |
| `NHOMMAHOA` | `XN` | Thực hiện chỉ định xét nghiệm | `{"thutu":2}` |
| `NHOMMAHOA` | `CLS` | Thực hiện chỉ định cận lâm sàng | `{"thutu":3}` |
| `NHOMMAHOA` | `C` | Chăm sóc điều dưỡng | `{"thutu":4}` |
| `NHOMMAHOA` | `TV` | Tư vấn, giáo dục sức khỏe | `{"thutu":5}` |
| `CHANDOANDD` | `HH` | Ho không hiệu quả liên quan đến yếu cơ hô hấp | `{"muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}` |

### 2.3 BẢNG 04 – Danh mục mã hóa

| nhom | maso | diengiai |
| ---| ---| --- |
| `T` | `1` | Thực hiện y lệnh thuốc uống |
| `T` | `2` | Thực hiện y lệnh thuốc tiêm |
| `T` | `3` | Truyền dịch |
| `T` | `5` | Đặt hậu môn |
| `T` | `6` | Thực hiện thuốc truyền |
| `CLS` | `1` | Xét nghiệm huyết học |
| `CLS` | `2` | Xét nghiệm sinh hóa máu |
| `CLS` | `3` | Xét nghiệm đường huyết mao mạch |
| `CLS` | `4` | Xét nghiệm nước tiểu |
| `CLS` | `6` | Siêu âm |
| `CLS` | `7` | Xquang |
| `CLS` | `12` | Xét nghiệm khác |
| `C` | `C2` | Đo dấu hiệu sinh tồn |
| `C` | `C3` | Báo BS khám |
| `C` | `C7` | Cho NB nằm tư thế thích hợp |
| `C` | `C13` | Theo dõi hô hấp |
| `C` | `C121` | Theo dõi tình trạng NB |
| `TV` | `1` | Nội quy của BV, khoa điều trị, chế độ BHYT |
| `TV` | `2` | Phổ biến các DV hiện có tại BV |
| `TV` | `3` | Các vấn đề ATNB: đề phòng té ngã, loét do tì đè, nhiễm khuẩn BV |
| `TV` | `4` | NB, người nhà phối hợp NVYT theo dõi tình trạng bệnh và báo triệu chứng bất thường |
| `TV` | `5` | Giải thích, trấn an tinh thần NB, người nhà |
| `TV` | `6` | Vệ sinh cá nhân, giường bệnh sạch sẽ |
| `TV` | `7` | Vận động, nghỉ ngơi |
| `TV` | `8` | SD thuốc an toàn và hiệu quả |
| `TV` | `9` | Tác dụng phụ của thuốc |
| `TV` | `10` | Chế độ dinh dưỡng theo YL |
| `TV` | `11` | GDSK về bệnh và cách chăm sóc |

```sql
INSERT INTO current.dmcs_mahoa (nhom, maso, diengiai, lienthong, thutu) VALUES
('C','C2','Đo dấu hiệu sinh tồn','{"BYT":"CS.02","SNOMED":"61746007"}',20);
```

* * *
## 3\. BẢNG 02 – Danh sách chỉ tiêu cụ thể (bản seed)
`apdung`: số = thứ tự hiển thị trong phiếu đó · không có key = phiếu đó không dùng chỉ tiêu này.

| maso | nhóm | Diễn giải | kieunhap | type\_dm | Đơn vị | min–max | apdung |
| ---| ---| ---| ---| ---| ---| ---| --- |
| `PHANCAP` | – | Phân cấp chăm sóc | DM | `PCCS` |  |  | C23:5 |
| `ND_TONGQUAT` | NHANDINH | Nhận định theo dõi | MEMO |  |  |  | C23:10 |
| `VS_MACH` | SINHTON | Mạch | SO |  | lần/phút | 20–250 | C1:20, C23:20 |
| `VS_NHIETDO` | SINHTON | Nhiệt độ | SO |  | °C | 30–43 | C1:21, C23:21 |
| `VS_HUYETAP` | SINHTON | Huyết áp | TEXT |  | mmHg |  | C1:22, C23:22 |
| `VS_IBP` | SINHTON | IBP | TEXT |  | mmHg |  | C1:23 |
| `VS_NHIPTHO` | SINHTON | Nhịp thở | SO |  | lần/phút | 5–99 | C1:24, C23:24 |
| `VS_SPO2` | SINHTON | SpO₂ | SO |  | % | 30–100 | C1:25, C23:25 |
| `VS_CANNANG` | SINHTON | Cân nặng | SO |  | kg | 0.5–200 | C23:26 |
| `VS_BMI` | SINHTON | BMI | TINH |  |  |  | C23:27 |
| `TT_TRIGIAC` | TOANTHAN | Tri giác (thang AVPU) | DM | `TRIGIAC` |  |  | C1:30, C23:31 |
| `TT_DANIEM` | TOANTHAN | Da, niêm mạc | DM | `DANIEM` |  |  | C1:31, C23:30 |
| `HH_MODE` | HOHAP\_MAY | Mode/PEEP | TEXT |  |  |  | C1:40 |
| `HH_FIO2` | HOHAP\_MAY | FiO₂ | SO |  | % | 21–100 | C1:41 |
| `HH_NKQ` | HOHAP\_MAY | NKQ/MKQ/CPAP | TEXT |  |  |  | C1:42 |
| `HH_OXY` | HOHAP\_OXY | Canula/Mask/HFNC/Bóp bóng | DM | `OXY` |  |  | C1:43, C23:41 |
| `HH_LITPHUT` | HOHAP\_OXY | Lít/phút | SO |  | l/p | 0–60 | C1:44, C23:42 |
| `HH_KIEUTHO` | HOHAP | Kiểu thở | DM\_TEXT | `KIEUTHO` |  |  | C1:45, C23:40 |
| `TH_CVP` | TUANHOAN | CVP | SO |  | cmH₂O | 0–40 | C1:50 |
| `TH_MACHTC` | TUANHOAN | Tính chất mạch | DM | `MACH_TC` |  |  | C1:51, C23:51 |
| `TH_CRT` | TUANHOAN | Thời gian đổ đầy mao mạch | DM | `CRT` |  |  | C1:52, C23:50 |
| `TH_CATHETER` | TUANHOAN | Catheter TMTT – ngoại biên | TEXT |  |  |  | C1:53 |
| `ND_KHAC` | NHANDINH | Nhận định khác | MEMO |  |  |  | C1:55 |
| `DD_CHEDOAN` | DINHDUONG | Chế độ ăn (súp, bột, cháo, sữa, nước) | DM (nhiều) | `CHEDOAN` |  |  | C1:60, C23:60 |
| `DD_LUONGAN` | DINHDUONG | Lượng ăn/lần | TEXT |  | ml |  | C1:61, C23:61 |
| `DL_LOAI` | DANLUU | Loại dẫn lưu/HMNT | TEXT |  |  |  | C1:70 |
| `DL_TINHTRANG` | DANLUU | Tình trạng | TEXT |  |  |  | C1:71 |
| `DL_SL_MAU` | DANLUU | Số lượng (ml) – Màu sắc | TEXT |  |  |  | C1:72 |
| `DV_DICHTRUYEN` | DICHVAO | Dịch truyền | MEMO |  |  |  | C1:80 |
| `DV_KHAC` | DICHVAO | Dịch khác (ăn, uống…) | MEMO |  |  |  | C1:81 |
| `DV_TONG` | DICHVAO | Tổng cộng | TINH |  | ml |  | C1:82 |
| `DR_NUOCTIEU` | DICHRA | Nước tiểu | TEXT |  |  |  | C1:90 |
| `DR_KHAC` | DICHRA | Dịch khác (dẫn lưu, chất nôn…) | TEXT |  |  |  | C1:91 |
| `DR_TONG` | DICHRA | Tổng cộng | TINH |  | ml |  | C1:92 |
| `CB_GIACNGU` | COBAN | Giấc ngủ, nghỉ ngơi | DM\_TEXT | `MUCDO3` |  |  | C23:100 |
| `CB_VESINH` | COBAN | Vệ sinh cá nhân (răng miệng, gội đầu…) | DM\_TEXT | `MUCDO3` |  |  | C1:100, C23:101 |
| `CB_TINHTHAN` | COBAN | Tinh thần | DM\_TEXT | `MUCDO3` |  |  | C23:102 |
| `CB_VANDONG` | COBAN | Vận động – PHCN (xoay trở, tập VTLT…) | TEXT |  |  |  | C1:101, C23:103 |
| `TD_CANHBAO` | TDKHAC | Cảnh báo sớm | TEXT |  |  |  | C23:110 |
| `TD_VIP` | TDKHAC | Đánh giá viêm tĩnh mạch (VIP score) | DM | `THANG_VIP` |  |  | C1:110, C23:111 |
| `TD_NIPS` | TD\_DAU | < 2 tháng tuổi (NIPS) | SO |  | điểm | 0–7 | C1:111, C23:112 |
| `TD_FLACC` | TD\_DAU | ≥ 2 tháng – 3 tuổi (FLACC) | SO |  | điểm | 0–10 | C1:112, C23:113 |
| `TD_FACES` | TD\_DAU | \> 3 tuổi (FACES) | SO |  | điểm | 0–10 | C1:113, C23:114 |
| `TD_BRADEN` | TDKHAC | Theo dõi loét (BRADEN) | DM | `THANG_BRADEN` |  |  | C1:114, C23:115 |
| `TD_MORSE` | TDKHAC | Nguy cơ té ngã (MORSE) | DM | `THANG_MORSE` |  |  | C1:115, C23:116 |
| `TD_PHU` | TDKHAC | Phù (toàn thân/chi trên/chi dưới) | TEXT |  |  |  | C1:116 |
| `TD_XHDD` | TDKHAC | Xuất huyết dưới da / Hematoma | MEMO |  |  |  | C1:117 |
| `TD_VT_VITRI` | TD\_VT | Vị trí (ngực, bụng…) | TEXT |  |  |  | C1:120 |
| `TD_VT_TT` | TD\_VT | Tình trạng (khô, rỉ dịch…) | TEXT |  |  |  | C1:121 |
| `TD_LOET_VITRI` | TD\_LOET | Vị trí (cùng cụt, bả vai…) | TEXT |  |  |  | C1:122 |
| `TD_LOET_TT` | TD\_LOET | Tình trạng (khô, rỉ dịch…) | TEXT |  |  |  | C1:123 |
| `TD_NKQ` | TD\_ONG | NKQ – Tình trạng | TEXT |  |  |  | C1:124 |
| `TD_SONDEDD` | TD\_ONG | Sonde DD – Tình trạng | TEXT |  |  |  | C1:125 |
| `TD_SONDETIEU` | TD\_ONG | Sonde tiểu – Tình trạng | TEXT |  |  |  | C1:126 |
| `TD_KHAC` | TDKHAC | Theo dõi khác | MEMO |  |  |  | C1:130, C23:117 |
| `CT_DIEUDUONG` | CANTHIEP | Can thiệp điều dưỡng | MEMO |  |  |  | C23:200 |
| `CT_BANGIAO` | CANTHIEP | Bàn giao | TEXT |  |  |  | C23:250 |

```sql
INSERT INTO current.dmcs_chitieu
  (maso, manhom, diengiai, kieunhap, type_dm, chon_nhieu, donvi, gt_min, gt_max, apdung, lienthong)
VALUES
('VS_MACH','SINHTON','Mạch','SO',NULL,false,'lần/phút',20,250,
   '{"CS_C1":20,"CS_C23":20}','{"BYT":"SH.01","LOINC":"8867-4"}'),
('HH_OXY','HOHAP_OXY','Canula/Mask/HFNC/Bóp bóng','DM','OXY',false,NULL,NULL,NULL,
   '{"CS_C1":43,"CS_C23":41}','{}'),
('DD_CHEDOAN','DINHDUONG','Chế độ ăn (súp, bột, cháo, sữa, nước)','DM','CHEDOAN',true,NULL,NULL,NULL,
   '{"CS_C1":60,"CS_C23":60}','{}');
```

> **4 dòng mã hóa can thiệp (Thực hiện thuốc / XN / CLS / Chăm sóc ĐD / Tư vấn GDSK) KHÔNG nằm ở BẢNG 02.** Chúng lấy trực tiếp từ BẢNG 03 `type='NHOMMAHOA'` và lưu vào `phieuchamsoc_ct.mahoa`. Lý do: cần thống kê được số lượt, và cần sinh khối "Nội dung mã hóa" ở cuối phiếu.
* * *
## 4\. Dữ liệu thật – lấy đúng từ phiếu Cấp 2-3, tờ 2, cột 07:00
**BẢNG 05**

```sql
INSERT INTO current.phieuchamsoc
  (maloai, mabn, makb, maba, iddienbien, makhoa, ngaychamsoc,
   hanhchinh, thongtinchung, chandoandd, manv_tao, trangthai)
VALUES ('CS_C23','63408','KB2026001','010307/26', 88123, 'NTH','2026-03-31',
'{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ",
  "phong":"Buồng 413","giuong":"H029","tenkhoa":"KHOA NỘI TỔNG HỢP",
  "chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại",
  "ms":"38/BV2","idbn":"63408"}',
'{"cannang":15,"bmi":16.62,"co_diung":false,
  "ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát, Vỗ rung dẫn lưu tư thế, Khuyến khích NB uống đủ nước, Hút đàm khi cần"}',
'[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp",
   "muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}]',
'DD0123', 0);
```

**BẢNG 06 – cột 1 (31/03 07:00)**

```sql
INSERT INTO current.phieuchamsoc_ct
  (idchamsoc, mabn, makb, maba, iddienbien, thutu, ngay, gio, ma_phancap, manv, tennv, giatri, mahoa)
VALUES (1001,'63408','KB2026001','010307/26',88123, 1,'2026-03-31','07:00','3',
 'DD0123','CN ĐD Nguyễn Dương Hồng Như',
'{
  "ND_TONGQUAT": "bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi chưa ghi nhận dị ứng",
  "VS_MACH": 134,
  "VS_NHIETDO": 37.5,
  "VS_NHIPTHO": 32,
  "VS_SPO2": 98,
  "VS_CANNANG": 15,
  "VS_BMI": 16.62,
  "TT_DANIEM": "HONG",
  "TT_TRIGIAC": "TINHTAO",
  "HH_KIEUTHO": {"ma":"BT","txt":null},
  "TH_CRT": "1_2S",
  "TH_MACHTC": "DEU",
  "DD_CHEDOAN": ["CHAO","SUA"],
  "DD_LUONGAN": "theo nhu cầu",
  "CB_GIACNGU": {"ma":"TOT"},
  "CB_VESINH": {"ma":"TOT"},
  "CB_VANDONG": "Bình thường",
  "TD_BRADEN": "KHONG",
  "TD_MORSE": "THAP",
  "CT_DIEUDUONG": "lau mát tích cực"
}',
'{
  "T":  ["1"],
  "C":  ["C2","C3","C7","C13","C121"],
  "TV": ["1","2","3","4","5","6","7","8","9","10","11"]
}');
```

**Ví dụ mã hóa có nội dung tự do (phiếu Cấp 1, cột 13:00)** – vừa mã vừa chữ trong cùng 1 mảng:

```json
{
  "T":   ["3", "5", "1"],
  "XN":  [{"txt":"Kính mời bs mắt soi đáy mắt"}],
  "CLS": ["1","2","4","6","7",
          {"txt":"Vi khuẩn nuôi cấy và định danh hệ thống tự động NTA"},
          {"txt":"AFB trực tiếp nhuộm Ziehl-Neelsen (4h-6h 23/7)"}],
  "TV":  ["4", {"txt":"hướng dẫn người nhà lau mát cho bé"}]
}
```

* * *
## 5\. Quy trình nhập liệu (góc nhìn điều dưỡng)
**B1 – Vào phiếu.** Từ màn hình bệnh nhân nội trú, chọn BN (`mabn`) → hệ thống lấy đợt điều trị hiện hành từ `qtdieutri` (`makb`, `maba`) → hiện danh sách phiếu chăm sóc của đợt.

**B2 – Tạo phiếu mới.** Chọn **loại phiếu** (Cấp 1 / Cấp 2-3, mặc định theo khoa) + **ngày chăm sóc** (mặc định hôm nay). Hệ thống:
*   Đọc `dmcs_giatri` type=`LOAIPHIEU` → biết MS biểu mẫu, số cột tối đa, layout.
*   Lấy `iddienbien` của đợt điều trị đang chọn từ `current.qtdieutri` (1 diễn biến → **nhiều tờ**).
*   **Tự sinh** **`toso`** = max(toso trong cùng `iddienbien` + `maloai`) + 1. Ô Tờ số trên form là readonly.
*   Snapshot hành chính từ `dmbenhnhan` + `qtdieutri` vào `hanhchinh`.
*   Không chặn trùng ngày nữa: cùng 1 ngày vẫn có thể mở tờ 2, tờ 3 khi hết chỗ cột. Chỉ cảnh báo nhẹ _"Diễn biến này đã có tờ số N cùng ngày, vẫn tạo tờ mới?"_

**B3 – Thêm cột thời điểm.** Bấm **\+ Cột** → popup: Giờ (bắt buộc), **Ngày (luôn cho sửa, cả 2 loại phiếu** – Q6 đã tách khỏi `ngaychamsoc` của tờ), Phân cấp CS, Điều dưỡng ký (mặc định = user đăng nhập, lấy `manv` qua `dmnhanvien.taikhoan`).

**B4 – Nhập giá trị.** Grid: dòng = chỉ tiêu (đã lọc + sắp theo `apdung`), cột = thời điểm. Editor tự đổi theo `kieunhap`. Ba phím tắt bắt buộc có:
*   **F9 Sao chép cột trước** → clone nguyên `giatri` + `mahoa` cột n-1, chỉ đổi giờ. Đây là thao tác chiếm ~80% thời gian nhập thực tế.
*   **Ctrl+C / Ctrl+V** khối ô như Excel.
*   **F2** mở MemoEdit toàn màn hình cho dòng nhận định.

**B5 – Chọn mã hóa can thiệp.** 5 dòng cuối grid dùng `CheckedComboBoxEdit` nạp từ `dmcs_mahoa` theo `nhom`. Hiển thị `C2, C3, C7`. Muốn ghi nội dung ngoài danh mục → gõ thẳng vào ô, hệ thống lưu thành `{"txt":"..."}`.

**B6 – Phần chung phiếu.** Tab dưới: Ghi chú điều dưỡng · Chẩn đoán ĐD + Mục tiêu (chọn mã từ B03 `type='CHANDOANDD'`, tự đổ mục tiêu gợi ý) · Tiền sử dị ứng · Bàn giao. **Cân nặng/Chiều cao/BMI không còn ở đây** (Q2: nhập theo cột trong lưới).

**B7 – Lưu.** Toàn bộ phiếu → 1 JSONB → `fn_cs_luu()`. Validate ở DB: bắt buộc, min/max, trùng ngày-giờ, `machitieu` lạ, `maso` mã hóa không tồn tại. Lỗi → `RAISE EXCEPTION`, rollback sạch, WinForm hiện đúng câu tiếng Việt.

**B8 – Ký, In, Khóa.** Ký → `trangthai=1`, ghi `manv_ky`. In → preview, xuất PDF, đính vào hồ sơ.
**Q7 – Khóa là thao tác thủ công, không tự động.** Người dùng bấm **Khóa phiếu** → `trangthai=2`, ghi `manv_khoa` + `ngaykhoa`. Muốn sửa lại thì bấm **Mở khóa** → về `trangthai=1`, ghi `manv_mokhoa` + `ngaymokhoa`. Mọi lần khóa/mở khóa/sửa đều vào `phieuchamsoc_log`. Ai được mở khóa thì để **phân quyền chức năng** quyết định (`PCS_MOKHOA`), không hard-code vai trò trong DB.

* * *
## 6\. Cách tạo FORM ĐỘNG
### 6.1 Nạp cấu hình – 1 lần khi mở form

```sql
SELECT current.fn_cs_cauhinh('CS_C23');
```

trả về 1 jsonb gồm 4 khối: `loaiphieu`, `nhom` (đã phẳng hóa nhãn nhiều cấp), `chitieu` (đã lọc theo `apdung ? maloai` và sắp theo `(apdung->>maloai)::int`), `giatri` (gom theo `type`), `mahoa` (gom theo `nhom`).

```sql
CREATE OR REPLACE FUNCTION current.fn_cs_cauhinh(p_maloai varchar)
RETURNS jsonb LANGUAGE sql STABLE AS $$
SELECT jsonb_build_object(
 'loaiphieu', (SELECT jsonb_build_object('maso',g.maso,'diengiai',g.diengiai) || g.thuoctinh
               FROM current.dmcs_giatri g WHERE g.type='LOAIPHIEU' AND g.maso=p_maloai),
 'chitieu', (SELECT coalesce(jsonb_agg(jsonb_build_object(
                'maso',c.maso,'diengiai',c.diengiai,
                'manhom',c.manhom,'tennhom',n.diengiai,
                'nhomcha',nc.diengiai,
                'kieunhap',c.kieunhap,'type_dm',c.type_dm,'chon_nhieu',c.chon_nhieu,
                'donvi',c.donvi,'gt_min',c.gt_min,'gt_max',c.gt_max,
                'batbuoc',c.batbuoc,'congthuc',c.congthuc,
                'thutu',(c.apdung->>p_maloai)::int)
              ORDER BY (c.apdung->>p_maloai)::int),'[]'::jsonb)
             FROM current.dmcs_chitieu c
             JOIN current.dmcs_nhom n  ON n.maso = c.manhom
             LEFT JOIN current.dmcs_nhom nc ON nc.maso = n.maso_cha
             WHERE c.sudung AND c.apdung ? p_maloai),
 'giatri', (SELECT coalesce(jsonb_object_agg(t.type, t.ds),'{}'::jsonb) FROM (
              SELECT g.type, jsonb_agg(jsonb_build_object('maso',g.maso,'diengiai',g.diengiai)
                                       ORDER BY g.thutu) AS ds
              FROM current.dmcs_giatri g WHERE g.sudung GROUP BY g.type) t),
 'mahoa', (SELECT coalesce(jsonb_object_agg(t.nhom, t.ds),'{}'::jsonb) FROM (
              SELECT m.nhom, jsonb_agg(jsonb_build_object('maso',m.maso,'diengiai',m.diengiai)
                                       ORDER BY m.thutu) AS ds
              FROM current.dmcs_mahoa m WHERE m.sudung GROUP BY m.nhom) t)
);
$$;
```

### 6.2 Dựng lưới

```plain
// DataTable pivot: dòng = chỉ tiêu, cột C1..Cn = thời điểm
var dt = new DataTable();
dt.Columns.Add("MASO");        // ẩn - key jsonb
dt.Columns.Add("NHOM");        // dùng để group, hiện dải "Chỉ số sinh tồn"
dt.Columns.Add("TENDONG");     // readonly, fixed left
foreach (var c in _cot) dt.Columns.Add("C" + c.ThuTu);

foreach (var ct in _cfg.ChiTieu)      // đã sắp sẵn theo thutu từ SQL
{
    var r = dt.NewRow();
    r["MASO"]    = ct.maso;
    r["NHOM"]    = string.IsNullOrEmpty(ct.nhomcha) ? ct.tennhom : ct.nhomcha + " › " + ct.tennhom;
    r["TENDONG"] = ct.diengiai + (string.IsNullOrEmpty(ct.donvi) ? "" : " (" + ct.donvi + ")");
    dt.Rows.Add(r);
}
// 5 dòng mã hóa nối vào cuối, MASO = "@T", "@XN", "@CLS", "@C", "@TV"
```

### 6.3 Editor động – cache RepositoryItem theo `maso`

```plain
private RepositoryItem GetEditor(string maso)
{
    if (_cache.ContainsKey(maso)) return _cache[maso];

    RepositoryItem ri;
    if (maso.StartsWith("@"))                       // dòng mã hóa
    {
        var cb = new RepositoryItemCheckedComboBoxEdit { SeparatorChar = ',' };
        foreach (var m in _cfg.MaHoa[maso.Substring(1)])
            cb.Items.Add(m.maso, m.maso + " - " + m.diengiai, CheckState.Unchecked, true);
        cb.TextEditStyle = TextEditStyles.Standard;  // cho gõ thêm nội dung tự do
        ri = cb;
    }
    else
    {
        var ct = _cfg.ChiTieu[maso];
        switch (ct.kieunhap)
        {
            case "SO":
                ri = new RepositoryItemSpinEdit {
                    MinValue = ct.gt_min ?? 0, MaxValue = ct.gt_max ?? 999999,
                    IsFloatValue = true, Mask = { EditMask = "n2" } };
                break;
            case "DM":
                if (ct.chon_nhieu) {
                    var cc = new RepositoryItemCheckedComboBoxEdit { SeparatorChar = ',' };
                    foreach (var g in _cfg.GiaTri[ct.type_dm])
                        cc.Items.Add(g.maso, g.diengiai, CheckState.Unchecked, true);
                    ri = cc;
                } else {
                    var lk = new RepositoryItemLookUpEdit {
                        DataSource = _cfg.GiaTri[ct.type_dm],
                        ValueMember = "maso", DisplayMember = "diengiai",
                        NullText = "", ShowHeader = false };
                    ri = lk;
                }
                break;
            case "DM_TEXT":
                ri = new RepositoryItemComboBoxEdit {
                    TextEditStyle = TextEditStyles.Standard };   // chọn được, gõ đè được
                foreach (var g in _cfg.GiaTri[ct.type_dm])
                    ((RepositoryItemComboBoxEdit)ri).Items.Add(g.diengiai);
                break;
            case "MEMO":  ri = new RepositoryItemMemoExEdit { ShowIcon = false }; break;
            case "BOOL":  ri = new RepositoryItemCheckEdit(); break;
            case "TINH":  ri = new RepositoryItemTextEdit { ReadOnly = true }; break;
            default:      ri = new RepositoryItemTextEdit(); break;
        }
    }
    gridControl.RepositoryItems.Add(ri);
    _cache[maso] = ri;
    return ri;
}

gridView.CustomRowCellEdit += (s, e) => {
    if (e.Column.FieldName.StartsWith("C") && char.IsDigit(e.Column.FieldName[1]))
        e.RepositoryItem = GetEditor((string)gridView.GetRowCellValue(e.RowHandle, "MASO"));
};
```

### 6.4 Cấu hình GridView
`RowAutoHeight = true` · `TENDONG` fixed left 260px, `AllowEdit=false` · group theo `NHOM`, `GroupFormat="{1}"`, không cho ungroup · `MultiSelectMode = CellSelect` để copy khối · `ShowGroupPanel = false` · header cột 2 dòng `31/03\r 07:00`.
### 6.5 Gom dữ liệu khi lưu

```plain
JObject BuildGiaTri(int colIndex)
{
    var o = new JObject();
    for (int i = 0; i < gridView.RowCount; i++)
    {
        var maso = (string)gridView.GetRowCellValue(i, "MASO");
        if (maso.StartsWith("@")) continue;
        var raw = gridView.GetRowCellValue(i, "C" + colIndex);
        if (raw == null || raw == DBNull.Value || string.IsNullOrWhiteSpace(raw.ToString())) continue;

        var ct = _cfg.ChiTieu[maso];
        switch (ct.kieunhap)
        {
            case "SO": case "TINH":
                o[maso] = decimal.Parse(raw.ToString(), CultureInfo.InvariantCulture); break;
            case "DM":
                o[maso] = ct.chon_nhieu
                    ? (JToken)new JArray(raw.ToString().Split(',').Select(x => x.Trim()))
                    : raw.ToString();
                break;
            case "DM_TEXT":
                var g = _cfg.TimGiaTri(ct.type_dm, raw.ToString());
                o[maso] = new JObject {
                    ["ma"]  = g != null ? g.maso : null,
                    ["txt"] = g != null ? null   : raw.ToString() };
                break;
            default:
                o[maso] = raw.ToString(); break;
        }
    }
    return o;
}
```

* * *
## 7\. Cách tạo REPORT ĐỘNG
### 7.1 Nguyên tắc
Số cột thay đổi (4 → 12) nên **không thiết kế cứng**. Report nhận đúng 2 thứ: **cấu hình** (`fn_cs_cauhinh`) và **dữ liệu** (`fn_cs_chitiet`), rồi dựng `XRTable` bằng code. Cùng 1 class `rptPhieuChamSoc` chạy cả 2 loại phiếu, chỉ khác `layout` đọc từ `thuoctinh`.
### 7.2 Bố cục

```plain
ReportHeader (RepeatEveryPage = true)
  ├ trái : SỞ Y TẾ / BỆNH VIỆN / KHOA        (từ hanhchinh)
  ├ giữa : PHIẾU THEO DÕI VÀ CHĂM SÓC (…)  + Tờ số
  ├ phải : MS · MABA · IDBN
  ├ dòng BN: Họ tên · Ngày sinh (tháng tuổi) · Giới tính · Phòng · Giường
  └ Chẩn đoán · Cân nặng/BMI (lấy cột đầu tiên) · Ngày chăm sóc (phieuchamsoc.ngaychamsoc) · Tiền sử dị ứng
Detail  → XRTable dựng runtime (mục 7.3)
ReportFooter
  ├ Nội dung mã hóa   (fn_cs_noidungmahoa)
  └ Chẩn đoán ĐD / Mục tiêu / Ghi chú điều dưỡng
```

Layout `C23`: khối footer chuyển thành **cột phải** của bảng chính, rộng 180px, merge dọc toàn bộ, dùng `XRRichText`.
### 7.3 Thuật toán dựng bảng

```plain
XRTable Build(PhieuModel m, CauHinhModel cfg)
{
    var cot = m.Cot;                       // đã cắt theo tờ
    var tbl = new XRTable { Borders = BorderSide.All,
                            Font = new Font("Times New Roman", 8f) };
    tbl.BeginInit();

    // --- 2 dòng header: Ngày / Giờ ---
    tbl.Rows.Add(HeaderRow("Ngày", cot.Select(c => c.Ngay.ToString("dd/MM"))));
    tbl.Rows.Add(HeaderRow("Giờ",  cot.Select(c => c.Gio.ToString(@"hh\:mm"))));

    // --- dòng chỉ tiêu ---
    string nhomTruoc = null, chaTruoc = null;
    foreach (var ct in cfg.ChiTieu)                       // đã sắp theo thutu
    {
        var row = new XRTableRow();
        // cột nhãn 1 (nhóm cha) - chỉ in ở dòng đầu của nhóm, dòng sau để trống
        row.Cells.Add(Cell(ct.nhomcha == chaTruoc ? "" : ct.nhomcha, 70, bold: true));
        // cột nhãn 2 (nhóm con hoặc nhóm)
        row.Cells.Add(Cell(ct.tennhom == nhomTruoc ? "" : ct.tennhom, 90, bold: true));
        // cột nhãn 3 (chỉ tiêu)
        row.Cells.Add(Cell(ct.diengiai + Unit(ct.donvi), 150));

        foreach (var c in cot)
            row.Cells.Add(Cell(Render(c.GiaTri, ct, cfg), 0));   // mục 7.4

        tbl.Rows.Add(row);
        chaTruoc = ct.nhomcha; nhomTruoc = ct.tennhom;
    }

    // --- 5 dòng mã hóa ---
    foreach (var nh in cfg.NhomMaHoaTheoThuTu)
        tbl.Rows.Add(MaHoaRow(nh, cot, cfg));

    // --- dòng ký tên ---
    // Q4: BẢNG 06 chỉ lưu manv. Tên đầy đủ do fn_cs_chitiet join current.dmnhanvien trả về.
    var ky = new XRTableRow { HeightF = 60 };
    ky.Cells.Add(Cell("Tên điều dưỡng thực hiện", 310));
    foreach (var c in cot) ky.Cells.Add(Cell(c.TenNv, 0, bold: true));
    tbl.Rows.Add(ky);

    tbl.EndInit();
    MergeVertical(tbl, 0);   // gộp ô trống cột 0 lên ô có chữ phía trên
    MergeVertical(tbl, 1);
    return tbl;
}
```

### 7.4 Render 1 ô – mã → chữ

```plain
string Render(JObject giatri, ChiTieuCfg ct, CauHinhModel cfg)
{
    var v = giatri[ct.maso];
    if (v == null || v.Type == JTokenType.Null) return "";

    switch (ct.kieunhap)
    {
        case "DM":
            if (v.Type == JTokenType.Array)
                return string.Join(", ", v.Select(x => cfg.TenGiaTri(ct.type_dm, (string)x)));
            return cfg.TenGiaTri(ct.type_dm, (string)v);
        case "DM_TEXT":
            var ma  = (string)v["ma"];
            var txt = (string)v["txt"];
            return ma != null ? cfg.TenGiaTri(ct.type_dm, ma) : txt;
        case "BOOL":  return (bool)v ? "x" : "";
        case "SO": case "TINH":
            return ((decimal)v).ToString("0.##", CultureInfo.InvariantCulture);
        default:      return (string)v;
    }
}
```

Dòng mã hóa in gọn `C2, C3, C7, C13, C121`, phần `{"txt":...}` in nguyên văn nối sau.
### 7.5 Khối "Nội dung mã hóa" – sinh tự động

```sql
CREATE OR REPLACE FUNCTION current.fn_cs_noidungmahoa(p_id bigint)
RETURNS jsonb LANGUAGE sql STABLE AS $$
WITH dung AS (
  SELECT k.key AS nhom, jsonb_array_elements(k.value) AS phantu
  FROM current.phieuchamsoc_ct ct, jsonb_each(ct.mahoa) k
  WHERE ct.idchamsoc = p_id
)
SELECT coalesce(jsonb_agg(x ORDER BY (x->>'thutu')::int), '[]'::jsonb)
FROM (
  SELECT jsonb_build_object(
    'nhom', d.nhom,
    'tennhom', g.diengiai,
    'thutu', coalesce((g.thuoctinh->>'thutu')::int, 99),
    'muc', jsonb_agg(DISTINCT jsonb_build_object(
              'maso', CASE WHEN jsonb_typeof(d.phantu)='string' THEN d.phantu #>> '{}' ELSE NULL END,
              'diengiai', CASE WHEN jsonb_typeof(d.phantu)='string'
                               THEN (SELECT m.diengiai FROM current.dmcs_mahoa m
                                      WHERE m.nhom = d.nhom AND m.maso = d.phantu #>> '{}')
                               ELSE d.phantu->>'txt' END))
  ) AS x
  FROM dung d
  LEFT JOIN current.dmcs_giatri g ON g.type='NHOMMAHOA' AND g.maso = d.nhom
  GROUP BY d.nhom, g.diengiai, g.thuoctinh
) s;
$$;
```

Kết quả in ra đúng định dạng bản giấy: _"- Chăm sóc điều dưỡng: \[C2\] Đo dấu hiệu sinh tồn, \[C3\] Báo BS khám, …"_
### 7.6 Phân tờ
`socot_toida` từ `thuoctinh` (C1 = 9, C23 = 4). Số cột > ngưỡng → cắt thành nhiều tờ, mỗi tờ lặp header, `Tờ số` tăng dần, và **khối Nội dung mã hóa chỉ liệt kê mã xuất hiện trong tờ đó** (đúng như PDF gốc: tờ 2 và tờ 3 có khối mã hóa khác nhau).
### 7.7 Thông số in
A4 **ngang** · margin 15/15/10/10mm · Times New Roman **8pt** · nhãn cấp 1: 70px, cấp 2: 90px, cấp 3: 150px · cột giá trị chia đều, tối thiểu 60px · `WordWrap = true` · `Borders = All`, 1px đen. Tên file: `PCS_{maba}_{maloai}_{ngaychamsoc}_To{n}.pdf`.

* * *
## 8\. Function lưu & đọc

| Function | Vai trò |
| ---| --- |
| `fn_cs_cauhinh(maloai)` | Metadata dựng form + report |
| `fn_cs_luu(jsonb)` → `idchamsoc` | 1 cửa ghi duy nhất, atomic, validate trong DB |
| `fn_cs_danhsach(mabn, makb, maba, maloai, tu, den)` | Danh sách phiếu của đợt điều trị |
| `fn_cs_chitiet(idchamsoc)` | 1 jsonb đủ dựng lại cả form lẫn report |
| `fn_cs_noidungmahoa(idchamsoc)` | Khối mã hóa cuối phiếu |
| `fn_cs_export(idchamsoc, hethong)` | Xuất theo mã liên thông |

**Validate trong** **`fn_cs_luu`** (cái mà jsonb làm mất, phải bù lại):

```sql
-- 1. key lạ
PERFORM 1 FROM jsonb_object_keys(v_giatri) k
 WHERE k NOT IN (SELECT maso FROM current.dmcs_chitieu WHERE sudung);
IF FOUND THEN RAISE EXCEPTION 'Chỉ tiêu không tồn tại trong danh mục'; END IF;

-- 2. ngoài khoảng min/max
PERFORM 1 FROM jsonb_each(v_giatri) e
  JOIN current.dmcs_chitieu c ON c.maso = e.key
 WHERE c.kieunhap = 'SO' AND jsonb_typeof(e.value) = 'number'
   AND ( (c.gt_min IS NOT NULL AND (e.value)::text::numeric < c.gt_min)
      OR (c.gt_max IS NOT NULL AND (e.value)::text::numeric > c.gt_max) );
IF FOUND THEN RAISE EXCEPTION 'Có giá trị ngoài khoảng cho phép'; END IF;

-- 3. chỉ tiêu bắt buộc
-- 4. mã hóa không có trong dmcs_mahoa (bỏ qua phần tử dạng {"txt":...})
-- 5. trùng (ngay, gio) trong cùng idchamsoc
-- 6. trangthai = 2 → cấm sửa
```

**Q4 – Lấy tên điều dưỡng lúc đọc** (không snapshot, join thẳng `dmnhanvien`):

```sql
SELECT ct.thutu, ct.ngay, ct.gio, ct.manv,
       btrim(coalesce(nv.holot,'') || ' ' || coalesce(nv.ten,'')) AS tennv
FROM current.phieuchamsoc_ct ct
LEFT JOIN current.dmnhanvien nv ON nv.manv = ct.manv
WHERE ct.idchamsoc = p_id
ORDER BY ct.thutu;
```

Học hàm (CN ĐD / ĐD CĐ / CĐ ĐD) đứng trước tên trong bản in: lấy từ trường học hàm của `dmnhanvien` nếu có, chưa có thì bổ sung 1 cột `hocham varchar(20)` vào `dmnhanvien`. Chữ ký hình ảnh **không lưu ở đây**, quy trình ký số xử lý riêng ở tầng PDF.

* * *
## 9\. Đánh đổi phải chấp nhận

| Mất gì | Bù bằng gì |
| ---| --- |
| Không có FK giữa `giatri` và `dmcs_chitieu` | Validate trong `fn_cs_luu` (mục 8) + job đối soát chạy đêm |
| Không có `NOT NULL` cho chỉ tiêu bắt buộc | Check trong function |
| Thống kê chậm nếu quét jsonb | Expression index cho chỉ tiêu số hay tra + materialized view pivot refresh đêm |
| Đổi tên option trong BẢNG 03 làm đổi cả phiếu cũ | Chấp nhận (đúng nghiệp vụ). Nếu cần chốt lịch sử → lưu `{"ma":"HONG","txt":"Hồng"}` |
| `maso` BẢNG 02 là key jsonb | QUY TẮC CỨNG: không bao giờ đổi `maso`. Sai thì `UPDATE ... jsonb_set` + rename hàng loạt |

* * *
## 10\. ✅ Các điểm ĐÃ CHỐT (26/07/2026)

| # | Vấn đề | Chốt | Đã áp vào |
| ---| ---| ---| --- |
| Q1 | `iddienbien` lấy đâu, quan hệ gì | Lấy từ `current.qtdieutri`. 1 diễn biến → nhiều tờ chăm sóc | BẢNG 05 + index `idx_pcs_db`, B2 quy trình |
| Q2 | Cân nặng/BMI ở header hay theo cột | Ghi nhận chi tiết → luôn theo cột, cho cả 2 loại phiếu. Thêm `VS_CHIEUCAO` | Mục 3.1, BẢNG 05 bỏ khỏi `thongtinchung` |
| Q3 | Tổng cộng ml cộng thế nào | Chưa rõ → để gõ text, `kieunhap = TEXT` | Mục 3.1 |
| Q4 | Chữ ký | Chỉ lưu `manv`. Ảnh/ký số có quy trình riêng | BẢNG 06 bỏ `tennv`, mục 8 join `dmnhanvien` |
| Q5 | Tờ số | Hệ thống tự sinh, readonly trên form | BẢNG 05 `toso` + `uq_pcs_toso`, B2 |
| Q6 | Ngày header vs ngày cột | Tách riêng 2 trường | `phieuchamsoc.ngaychamsoc` ≠ `phieuchamsoc_ct.ngay` |
| Q7 | Khóa phiếu | Người dùng tự bấm, không auto. Mở khóa theo phân quyền | BẢNG 05 4 cột log khóa, B8 |

* * *
## 11\. Dữ liệu mẫu đầy đủ – đọc để hình dung end-to-end
Kịch bản: bệnh nhi **Trịnh Ngọc Linh Đan**, đợt điều trị `010307/26` tại Khoa Nội Tổng Hợp, làm phiếu **Cấp 2-3 tờ số 2** ngày 31/03/2026 với 4 cột thời điểm. Toàn bộ số liệu lấy nguyên văn từ bản PDF gốc.

### 11.0 Dữ liệu nền có sẵn (không tạo mới)
**`current.dmbenhnhan`**

| mabn | tenbn | ngaysinh | gioitinh |
| ---| ---| ---| --- |
| `63408` | Trịnh Ngọc Linh Đan | 2023-05-27 | Nữ |
| `163907` | Dương Trọng Phú | 2026-04-09 | Nam |

**`current.qtdieutri`** ← nguồn của `iddienbien` (Q1)

| iddienbien | mabn | makb | maba | makhoa | phong | giuong | ngayvao | chandoan |
| ---| ---| ---| ---| ---| ---| ---| ---| --- |
| `88123` | `63408` | `KB2026001` | `010307/26` | NTH | Buồng 413 | H029 | 2026-03-28 | \[J06.9\] Nhiễm trùng đường hô hấp trên cấp, không phân loại |
| `91007` | `163907` | `KB2026455` | `022580/26` | HSTC | Buồng 1 | H014 | 2026-07-12 | \[M30.3\] Hội chứng hạch bạch huyết niêm mạc \[Kawasaki\] (thể không điển hình) |

**`current.dmnhanvien`** ← Q4 chỉ lưu `manv`, tên in ra join từ đây

| manv | holot | ten | taikhoan | hocham\* |
| ---| ---| ---| ---| --- |
| `DD0123` | Nguyễn Dương Hồng | Như | nhund | CN ĐD |
| `DD0456` | Nguyễn Huỳnh | Hương | huongnh | ĐD |
| `DD0789` | Phan Thị Bích | Ngọc | ngocptb | ĐD CĐ |
| `DD0790` | Vũ Thị | Manh | manhvt | CN ĐD |
| `DD0901` | Nguyễn Thị Mỹ | Ý | yntm | CĐ ĐD |

\* `hocham` là cột **cần bổ sung** vào `dmnhanvien`, hiện chưa có. In ra sẽ là `CN ĐD Nguyễn Dương Hồng Như`.

### 11.1 BẢNG 01 `dmcs_nhom` – các dòng dùng trong ví dụ

| maso | diengiai | maso\_cha | thutu | lienthong |
| ---| ---| ---| ---| --- |
| `NHANDINH` | Nhận định theo dõi |  | 10 | `{}` |
| `SINHTON` | Chỉ số sinh tồn, sinh trắc |  | 20 | `{"BYT":"ST"}` |
| `TOANTHAN` | Toàn thân |  | 30 | `{}` |
| `HOHAP` | Hô hấp |  | 40 | `{"BYT":"HH","FHIR":"respiratory"}` |
| `HOHAP_OXY` | Thở oxy | `HOHAP` | 42 | `{}` |
| `TUANHOAN` | Tuần hoàn |  | 50 | `{}` |
| `DINHDUONG` | Dinh dưỡng |  | 60 | `{}` |
| `COBAN` | Chăm sóc cơ bản |  | 100 | `{}` |
| `TDKHAC` | Theo dõi khác |  | 110 | `{}` |
| `CANTHIEP` | Can thiệp điều dưỡng |  | 200 | `{}` |

### 11.2 BẢNG 02 `dmcs_chitieu` – các dòng dùng trong ví dụ (đã áp Q2, Q3)

| maso | manhom | diengiai | kieunhap | type\_dm | chon\_nhieu | donvi | gt\_min | gt\_max | apdung |
| ---| ---| ---| ---| ---| ---| ---| ---| ---| --- |
| `PHANCAP` | `CANTHIEP` | Phân cấp chăm sóc | DM | `PCCS` | false |  |  |  | `{"CS_C23":5}` |
| `ND_TONGQUAT` | `NHANDINH` | Nhận định theo dõi | MEMO |  | false |  |  |  | `{"CS_C23":10}` |
| `VS_MACH` | `SINHTON` | Mạch | SO |  | false | lần/phút | 20 | 250 | `{"CS_C1":20,"CS_C23":20}` |
| `VS_NHIETDO` | `SINHTON` | Nhiệt độ | SO |  | false | °C | 30 | 43 | `{"CS_C1":21,"CS_C23":21}` |
| `VS_HUYETAP` | `SINHTON` | Huyết áp | TEXT |  | false | mmHg |  |  | `{"CS_C1":22,"CS_C23":22}` |
| `VS_NHIPTHO` | `SINHTON` | Nhịp thở | SO |  | false | lần/phút | 5 | 99 | `{"CS_C1":24,"CS_C23":24}` |
| `VS_SPO2` | `SINHTON` | SpO₂ | SO |  | false | % | 30 | 100 | `{"CS_C1":25,"CS_C23":25}` |
| `VS_CANNANG` | `SINHTON` | Cân nặng | SO |  | false | kg | 0.5 | 200 | `{"CS_C1":26,"CS_C23":26}` |
| `VS_CHIEUCAO` | `SINHTON` | Chiều cao | SO |  | false | cm | 20 | 220 | `{"CS_C1":27,"CS_C23":27}` |
| `VS_BMI` | `SINHTON` | BMI | TINH |  | false |  |  |  | `{"CS_C1":28,"CS_C23":28}` |
| `TT_DANIEM` | `TOANTHAN` | Da, niêm mạc | DM | `DANIEM` | false |  |  |  | `{"CS_C1":31,"CS_C23":30}` |
| `TT_TRIGIAC` | `TOANTHAN` | Tri giác | DM | `TRIGIAC` | false |  |  |  | `{"CS_C1":30,"CS_C23":31}` |
| `HH_KIEUTHO` | `HOHAP` | Kiểu thở | DM\_TEXT | `KIEUTHO` | false |  |  |  | `{"CS_C1":45,"CS_C23":40}` |
| `HH_OXY` | `HOHAP_OXY` | Canula/Mask/HFNC/Bóp bóng | DM | `OXY` | false |  |  |  | `{"CS_C1":43,"CS_C23":41}` |
| `HH_LITPHUT` | `HOHAP_OXY` | Lít/phút | SO |  | false | l/p | 0 | 60 | `{"CS_C1":44,"CS_C23":42}` |
| `TH_CRT` | `TUANHOAN` | Thời gian đổ đầy mao mạch | DM | `CRT` | false |  |  |  | `{"CS_C1":52,"CS_C23":50}` |
| `TH_MACHTC` | `TUANHOAN` | Tính chất mạch | DM | `MACH_TC` | false |  |  |  | `{"CS_C1":51,"CS_C23":51}` |
| `DD_CHEDOAN` | `DINHDUONG` | Chế độ ăn | DM | `CHEDOAN` | true |  |  |  | `{"CS_C1":60,"CS_C23":60}` |
| `DD_LUONGAN` | `DINHDUONG` | Lượng ăn/lần | TEXT |  | false | ml |  |  | `{"CS_C1":61,"CS_C23":61}` |
| `CB_GIACNGU` | `COBAN` | Giấc ngủ, nghỉ ngơi | DM\_TEXT | `MUCDO3` | false |  |  |  | `{"CS_C23":100}` |
| `CB_VESINH` | `COBAN` | Vệ sinh cá nhân | DM\_TEXT | `MUCDO3` | false |  |  |  | `{"CS_C1":100,"CS_C23":101}` |
| `CB_VANDONG` | `COBAN` | Vận động – PHCN | TEXT |  | false |  |  |  | `{"CS_C1":101,"CS_C23":103}` |
| `TD_BRADEN` | `TDKHAC` | Theo dõi loét (BRADEN) | DM | `THANG_BRADEN` | false |  |  |  | `{"CS_C1":114,"CS_C23":115}` |
| `TD_MORSE` | `TDKHAC` | Nguy cơ té ngã (MORSE) | DM | `THANG_MORSE` | false |  |  |  | `{"CS_C1":115,"CS_C23":116}` |
| `DV_TONG` | `DICHVAO` | Tổng cộng | TEXT |  | false | ml |  |  | `{"CS_C1":82}` |
| `DR_TONG` | `DICHRA` | Tổng cộng | TEXT |  | false | ml |  |  | `{"CS_C1":92}` |
| `CT_DIEUDUONG` | `CANTHIEP` | Can thiệp điều dưỡng | MEMO |  | false |  |  |  | `{"CS_C23":200}` |
| `CT_BANGIAO` | `CANTHIEP` | Bàn giao | TEXT |  | false |  |  |  | `{"CS_C23":250}` |

### 11.3 BẢNG 03 `dmcs_giatri` – các dòng dùng trong ví dụ

| type | maso | diengiai | thuoctinh | thutu |
| ---| ---| ---| ---| --- |
| `LOAIPHIEU` | `CS_C23` | Phiếu theo dõi và chăm sóc (Cấp 2-3) | `{"ms":"38/BV2","socot_toida":4,"layout":"C23"}` | 2 |
| `PCCS` | `3` | Cấp III |  | 3 |
| `DANIEM` | `HONG` | Hồng |  | 1 |
| `TRIGIAC` | `TINHTAO` | Tỉnh táo | `{"avpu":"A"}` | 1 |
| `KIEUTHO` | `BT` | Bình thường |  | 1 |
| `CRT` | `1_2S` | Khoảng 1-2 giây | `{"giay_tu":1,"giay_den":2}` | 1 |
| `MACH_TC` | `DEU` | Đều |  | 1 |
| `CHEDOAN` | `CHAO` | Cháo |  | 1 |
| `CHEDOAN` | `SUA` | Sữa |  | 2 |
| `MUCDO3` | `TOT` | Tốt |  | 1 |
| `THANG_BRADEN` | `KHONG` | Không nguy cơ | `{"diem_tu":19,"diem_den":23}` | 1 |
| `THANG_MORSE` | `THAP` | Nguy cơ thấp | `{"diem_tu":0,"diem_den":24}` | 1 |
| `NHOMMAHOA` | `T` | Thực hiện thuốc theo chỉ định | `{"thutu":1}` | 1 |
| `NHOMMAHOA` | `C` | Chăm sóc điều dưỡng | `{"thutu":4}` | 4 |
| `NHOMMAHOA` | `TV` | Tư vấn, giáo dục sức khỏe | `{"thutu":5}` | 5 |
| `CHANDOANDD` | `HH` | Ho không hiệu quả liên quan đến yếu cơ hô hấp | `{"muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}` | 1 |

### 11.4 BẢNG 04 `dmcs_mahoa` – các dòng dùng trong ví dụ

| nhom | maso | diengiai | lienthong |
| ---| ---| ---| --- |
| `T` | `1` | Thực hiện y lệnh thuốc uống | `{"BYT":"T.01"}` |
| `C` | `C2` | Đo dấu hiệu sinh tồn | `{"BYT":"CS.02","SNOMED":"61746007"}` |
| `C` | `C3` | Báo BS khám | `{"BYT":"CS.03"}` |
| `C` | `C7` | Cho NB nằm tư thế thích hợp | `{}` |
| `C` | `C13` | Theo dõi hô hấp | `{}` |
| `C` | `C121` | Theo dõi tình trạng NB | `{}` |
| `TV` | `1` | Nội quy của BV, khoa điều trị, chế độ BHYT | `{}` |
| `TV` | `2` | Phổ biến các DV hiện có tại BV | `{}` |
| `TV` | `3` | Các vấn đề ATNB: đề phòng té ngã, loét do tì đè, nhiễm khuẩn BV | `{}` |
| `TV` | `4` | NB, người nhà phối hợp NVYT theo dõi và báo triệu chứng bất thường | `{}` |
| `TV` | `5` | Giải thích, trấn an tinh thần NB, người nhà | `{}` |
| `TV` | `6` | Vệ sinh cá nhân, giường bệnh sạch sẽ | `{}` |
| `TV` | `7` | Vận động, nghỉ ngơi | `{}` |
| `TV` | `8` | SD thuốc an toàn và hiệu quả | `{}` |
| `TV` | `9` | Tác dụng phụ của thuốc | `{}` |
| `TV` | `10` | Chế độ dinh dưỡng theo YL | `{}` |
| `TV` | `11` | GDSK về bệnh và cách chăm sóc | `{}` |

### 11.5 BẢNG 05 `phieuchamsoc` – 3 tờ của cùng 1 diễn biến

| idchamsoc | maloai | mabn | makb | maba | iddienbien | makhoa | ngaychamsoc | toso | manv\_tao | trangthai |
| ---| ---| ---| ---| ---| ---| ---| ---| ---| ---| --- |
| `1000` | `CS_C23` | `63408` | `KB2026001` | `010307/26` | `88123` | NTH | 2026-03-30 | 1 | `DD0123` | 2 (khóa) |
| `1001` | `CS_C23` | `63408` | `KB2026001` | `010307/26` | `88123` | NTH | 2026-03-31 | 2 | `DD0123` | 1 (đã ký) |
| `1002` | `CS_C23` | `63408` | `KB2026001` | `010307/26` | `88123` | NTH | 2026-04-01 | 3 | `DD0789` | 0 (nháp) |

→ Q1 & Q5 nhìn thấy rõ: cùng `iddienbien = 88123`, `toso` chạy 1 → 2 → 3 tự động.

**Chi tiết 3 cột jsonb của tờ** **`1001`**

| Cột | Nội dung |
| ---| --- |
| `hanhchinh` | `{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ","ngayvaovien":"2026-03-28","phong":"Buồng 413","giuong":"H029","tenkhoa":"KHOA NỘI TỔNG HỢP","chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại","ms":"38/BV2","idbn":"63408"}` |
| `thongtinchung` | `{"co_diung":false,"tiensudiung":null,"ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát, Vỗ rung dẫn lưu tư thế, Khuyến khích NB uống đủ nước, Hút đàm khi cần","bangiao":null}` |
| `chandoandd` | `[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp","muctieu":"NB ho tống đàm hiệu quả sau can thiệp","ketqua":null}]` |

### 11.6 BẢNG 06 `phieuchamsoc_ct` – 4 cột thời điểm của tờ `1001`
**Phần khóa & metadata (Q4: chỉ** **`manv`****, không lưu tên)**

| id | idchamsoc | mabn | maba | iddienbien | thutu | ngay | gio | ma\_phancap | manv |
| ---| ---| ---| ---| ---| ---| ---| ---| ---| --- |
| `5001` | `1001` | `63408` | `010307/26` | `88123` | 1 | 2026-03-31 | 07:00 | `3` | `DD0123` |
| `5002` | `1001` | `63408` | `010307/26` | `88123` | 2 | 2026-03-31 | 10:00 | `3` | `DD0123` |
| `5003` | `1001` | `63408` | `010307/26` | `88123` | 3 | 2026-03-31 | 13:00 | `3` | `DD0123` |
| `5004` | `1001` | `63408` | `010307/26` | `88123` | 4 | 2026-03-31 | 19:00 | `3` | `DD0456` |

**Cột** **`giatri`** **(jsonb) – nhìn ngang cho dễ so sánh 4 thời điểm**

| Key trong jsonb | 5001 (07:00) | 5002 (10:00) | 5003 (13:00) | 5004 (19:00) |
| ---| ---| ---| ---| --- |
| `ND_TONGQUAT` | "bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi chưa ghi nhận dị ứng" | "bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi" | (như 10:00) | (như 10:00) |
| `VS_MACH` | `134` | `130` | `128` | `130` |
| `VS_NHIETDO` | `37.5` | `37` | `37` | `37` |
| `VS_NHIPTHO` | `32` | `30` | `30` | `30` |
| `VS_SPO2` | `98` | `98` | `98` | `98` |
| `VS_CANNANG` | `15` | `15` | `15` | `15` |
| `VS_CHIEUCAO` | `95` | `95` | `95` | `95` |
| `VS_BMI` | `16.62` | `16.62` | `16.62` | `16.62` |
| `TT_DANIEM` | `"HONG"` | `"HONG"` | `"HONG"` | `"HONG"` |
| `TT_TRIGIAC` | `"TINHTAO"` | `"TINHTAO"` | `"TINHTAO"` | `"TINHTAO"` |
| `HH_KIEUTHO` | `{"ma":"BT"}` | `{"ma":"BT"}` | `{"ma":"BT"}` | `{"ma":"BT"}` |
| `TH_CRT` | `"1_2S"` | `"1_2S"` | `"1_2S"` | `"1_2S"` |
| `TH_MACHTC` | `"DEU"` | `"DEU"` | `"DEU"` | `"DEU"` |
| `DD_CHEDOAN` | `["CHAO","SUA"]` | `["CHAO","SUA"]` | `["CHAO","SUA"]` | `["CHAO","SUA"]` |
| `DD_LUONGAN` | `"theo nhu cầu"` | `"theo nhu cầu"` | `"theo nhu cầu"` | `"theo nhu cầu"` |
| `CB_GIACNGU` | `{"ma":"TOT"}` | `{"ma":"TOT"}` | `{"ma":"TOT"}` | `{"ma":"TOT"}` |
| `CB_VESINH` | `{"ma":"TOT"}` | `{"ma":"TOT"}` | `{"ma":"TOT"}` | `{"ma":"TOT"}` |
| `CB_VANDONG` | `"Bình thường"` | `"Bình thường"` | `"Bình thường"` | `"Bình thường"` |
| `TD_BRADEN` | `"KHONG"` | `"KHONG"` | `"KHONG"` | `"KHONG"` |
| `TD_MORSE` | `"THAP"` | `"THAP"` | `"THAP"` | `"THAP"` |
| `CT_DIEUDUONG` | `"lau mát tích cực"` | `"lau mát tích cực"` | `"lau mát tích cực"` | `"lau mát tích cực"` |
| `VS_HUYETAP` | (không có key) | (không có key) | (không có key) | (không có key) |

> Ô trống = **không có key trong jsonb**, chứ không lưu `null`. Đây là lý do jsonb hợp: phiếu Cấp 2-3 bỏ trống Huyết áp thì file nhẹ hẳn, mà cột vẫn in ra vì dòng BẢNG 06 vẫn tồn tại.  
> 4 cột giống nhau ~90% → nút **F9 Sao chép cột trước** là bắt buộc.

**Cột** **`mahoa`** **(jsonb)**

| id | mahoa |
| ---| --- |
| `5001` | `{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}` |
| `5002` | `{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}` |
| `5003` | `{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}` |
| `5004` | `{"T":["1"],"C":["C2","C3","C7","C13","C121"],"TV":["1","2","3","4","5","6","7","8","9","10","11"]}` |

### 11.7 Script chèn trọn bộ ví dụ

```sql
-- BẢNG 05: tờ số tự sinh
INSERT INTO current.phieuchamsoc
 (idchamsoc, maloai, mabn, makb, maba, iddienbien, makhoa, ngaychamsoc, toso,
  hanhchinh, thongtinchung, chandoandd, manv_tao, trangthai)
VALUES (1001,'CS_C23','63408','KB2026001','010307/26',88123,'NTH','2026-03-31',
 coalesce((SELECT max(toso)+1 FROM current.phieuchamsoc
            WHERE iddienbien=88123 AND maloai='CS_C23'),1),
'{"tenbn":"Trịnh Ngọc Linh Đan","ngaysinh":"2023-05-27","gioitinh":"Nữ",
  "ngayvaovien":"2026-03-28","phong":"Buồng 413","giuong":"H029",
  "tenkhoa":"KHOA NỘI TỔNG HỢP",
  "chandoan":"[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại",
  "ms":"38/BV2","idbn":"63408"}',
'{"co_diung":false,"tiensudiung":null,
  "ghichu_dd":"Hướng dẫn tập thở + ho có kiểm soát, Vỗ rung dẫn lưu tư thế, Khuyến khích NB uống đủ nước, Hút đàm khi cần"}',
'[{"stt":1,"ma":"HH","chandoan":"Ho không hiệu quả liên quan đến yếu cơ hô hấp",
   "muctieu":"NB ho tống đàm hiệu quả sau can thiệp"}]',
'DD0123', 0);

-- BẢNG 06: 4 cột thời điểm
INSERT INTO current.phieuchamsoc_ct
 (id, idchamsoc, mabn, makb, maba, iddienbien, thutu, ngay, gio, ma_phancap, manv, giatri, mahoa)
VALUES
(5001,1001,'63408','KB2026001','010307/26',88123,1,'2026-03-31','07:00','3','DD0123',
'{"ND_TONGQUAT":"bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi chưa ghi nhận dị ứng",
  "VS_MACH":134,"VS_NHIETDO":37.5,"VS_NHIPTHO":32,"VS_SPO2":98,
  "VS_CANNANG":15,"VS_CHIEUCAO":95,"VS_BMI":16.62,
  "TT_DANIEM":"HONG","TT_TRIGIAC":"TINHTAO","HH_KIEUTHO":{"ma":"BT"},
  "TH_CRT":"1_2S","TH_MACHTC":"DEU",
  "DD_CHEDOAN":["CHAO","SUA"],"DD_LUONGAN":"theo nhu cầu",
  "CB_GIACNGU":{"ma":"TOT"},"CB_VESINH":{"ma":"TOT"},"CB_VANDONG":"Bình thường",
  "TD_BRADEN":"KHONG","TD_MORSE":"THAP","CT_DIEUDUONG":"lau mát tích cực"}',
'{"T":["1"],"C":["C2","C3","C7","C13","C121"],
  "TV":["1","2","3","4","5","6","7","8","9","10","11"]}'),

(5004,1001,'63408','KB2026001','010307/26',88123,4,'2026-03-31','19:00','3','DD0456',
'{"ND_TONGQUAT":"bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi",
  "VS_MACH":130,"VS_NHIETDO":37,"VS_NHIPTHO":30,"VS_SPO2":98,
  "VS_CANNANG":15,"VS_CHIEUCAO":95,"VS_BMI":16.62,
  "TT_DANIEM":"HONG","TT_TRIGIAC":"TINHTAO","HH_KIEUTHO":{"ma":"BT"},
  "TH_CRT":"1_2S","TH_MACHTC":"DEU",
  "DD_CHEDOAN":["CHAO","SUA"],"DD_LUONGAN":"theo nhu cầu",
  "CB_GIACNGU":{"ma":"TOT"},"CB_VESINH":{"ma":"TOT"},"CB_VANDONG":"Bình thường",
  "TD_BRADEN":"KHONG","TD_MORSE":"THAP","CT_DIEUDUONG":"lau mát tích cực"}',
'{"T":["1"],"C":["C2","C3","C7","C13","C121"],
  "TV":["1","2","3","4","5","6","7","8","9","10","11"]}');
```

### 11.8 Từ dữ liệu trên ra bản in

| Ô trên giấy | Lấy từ đâu |
| ---| --- |
| KHOA NỘI TỔNG HỢP | `phieuchamsoc.hanhchinh->>'tenkhoa'` |
| MS: 38/BV2 | `dmcs_giatri.thuoctinh->>'ms'` (type=`LOAIPHIEU`) |
| MABA: 010307/26 · IDBN: 63408 | `phieuchamsoc.maba` · `hanhchinh->>'idbn'` |
| Tờ số: 2 | `phieuchamsoc.toso` (tự sinh) |
| Cân nặng 15 / BMI 16.62 (header Cấp 1) | `giatri->>'VS_CANNANG'` của cột đầu tiên |
| Header cột: `31/03` + `07:00` | `phieuchamsoc_ct.ngay` + `.gio` |
| `[3] Cấp III` | `ma_phancap` → `dmcs_giatri(type='PCCS', maso='3')` |
| `134` | `giatri->>'VS_MACH'` |
| `Hồng` | `giatri->>'TT_DANIEM'` = `HONG` → `dmcs_giatri(type='DANIEM')` |
| `Cháo, sữa` | `giatri->'DD_CHEDOAN'` = `["CHAO","SUA"]` → join + `string_agg` |
| `C2, C3, C7, C13, C121` | `mahoa->'C'`, in nguyên mã |
| Khối "Nội dung mã hóa" | `fn_cs_noidungmahoa(1001)` gộp mã của cả 4 cột |
| `CN ĐD Nguyễn Dương Hồng Như` | `manv='DD0123'` → join `dmnhanvien` (`hocham + holot + ten`) |

### 11.9 Còn thiếu gì? (tự kiểm)
- [ ] `dmnhanvien` chưa có cột `hocham` (CN ĐD / ĐD CĐ / CĐ ĐD) → cần bổ sung, nếu không bản in thiếu học hàm.
- [ ] Tên `iddienbien` thực tế trong `qtdieutri` là gì? Đang giả định. Nếu khóa chính là `(mabn, makb, maba)` thì bỏ `iddienbien` và dùng bộ 3 khóa.
- [ ] Chưa có bảng `phieuchamsoc_log` trong DDL v2 (Q7 cần log khóa/mở khóa) → thêm khi chốt.
- [ ] Danh mục `dmcs_giatri` cho `THANG_VIP`, `NIPS/FLACC/FACES` mới seed vài dòng, cần bộ đầy đủ theo quy định BV.
- [ ] Quyền `PCS_MOKHOA` gắn vào hệ thống phân quyền nào của app hiện tại?

# PLAN v3 – App demo phiếu chăm sóc chạy độc lập

# PLAN v3 – App demo phiếu chăm sóc chạy độc lập
> **Trạng thái:** Kế hoạch triển khai chi tiết cho agents. Đây là app demo độc lập, chạy được ngay trên PostgreSQL 11, sau đó mới ráp từng phần vào hệ thống thật.  
> **Mục tiêu cứng:** bám sát mẫu phiếu Cấp 1 và Cấp 2-3, thiết kế động bằng metadata + JSONB, không lưu số tờ in. Số tờ được tính lúc in theo cấu hình số cột: ví dụ 10 cột chăm sóc, cấu hình 4 cột/trang → 3 tờ.
* * *
## 1\. Vai trò, mục tiêu và kết quả đầu ra
### 1.1 Vai trò của app demo
App demo là **sandbox nghiệp vụ độc lập**, có dữ liệu mô phỏng gần dữ liệu thật và đầy đủ luồng:

```plain
Chọn bệnh nhân / đợt điều trị
        ↓
Tạo phiếu chăm sóc
        ↓
Sinh form động từ danh mục
        ↓
Nhập nhiều cột thời điểm
        ↓
Lưu toàn bộ payload JSONB qua PostgreSQL function
        ↓
Xem / sửa / xóa mềm / khóa
        ↓
Chọn phiếu và nhóm cột để in
        ↓
Preview / PDF / in giấy
        ↓
Xem báo cáo theo ngày, tháng, bệnh nhân, khoa, loại phiếu
```

### 1.2 Mục tiêu kỹ thuật
*   Chạy trên **.NET Framework 4.5**.
*   Ngôn ngữ **C# 5/6**.
*   Kết nối PostgreSQL bằng **Npgsql 2.2.3**.
*   UI DevExpress **17.1**.
*   JSON bằng **Newtonsoft.Json 13.0.3**.
*   Database PostgreSQL **11**.
*   Mọi bảng mới liên quan chăm sóc bắt đầu bằng tiền tố **`cs_`**.
*   Form và report không hard-code toàn bộ dòng phiếu; cấu hình chỉ tiêu trong database.
*   Dữ liệu nhập được gửi vào function PostgreSQL bằng JSONB.
*   Không lưu `toso`; số tờ chỉ là kết quả của thuật toán in.
*   Có log tại các bước quan trọng: mở form, tạo, lưu, sửa, xóa mềm, khóa, in, xuất PDF, lỗi function.
### 1.3 Kết quả đầu ra phải bàn giao
1. Solution Visual Studio chạy được trên máy demo.
2. Script database chạy từ database trắng.
3. Script có thể chạy lại nhiều lần, không lỗi vì bảng/cột/index/function đã tồn tại.
4. Bộ dữ liệu mẫu cho bệnh nhân, đợt điều trị, nhân viên, danh mục, phiếu Cấp 1, phiếu Cấp 2-3.
5. Form danh sách bệnh nhân/đợt điều trị.
6. Form danh sách phiếu chăm sóc.
7. Form nhập phiếu động.
8. Form xem JSON payload và JSON chi tiết để kiểm tra độc lập.
9. Report động Cấp 1 và Cấp 2-3.
10. Form báo cáo theo ngày/tháng.
11. Bộ test SQL và test UI có checklist pass/fail.
12. Tài liệu hướng dẫn chạy demo và ráp vào hệ thống thật.

* * *
## 2\. Phạm vi form và cách tổ chức solution
### 2.1 Các project

```plain
CsCareDemo.sln
│
├── CsCareDemo.Domain
│   ├── DTO JSON
│   ├── Model cấu hình
│   ├── Model report
│   └── Enum / hằng số
│
├── CsCareDemo.Data
│   ├── DbConnectionFactory
│   ├── CsCareRepository
│   ├── ConfigRepository
│   ├── PatientRepository
│   ├── CareRepository
│   ├── ReportRepository
│   └── AuditRepository
│
├── CsCareDemo.WinForms
│   ├── frmMain
│   ├── frmBenhNhan
│   ├── frmPhieuChamSocList
│   ├── frmPhieuChamSocEdit
│   ├── frmPhieuJsonViewer
│   ├── frmPhieuPrintSelect
│   └── frmBaoCaoChamSoc
│
├── CsCareDemo.Reports
│   ├── rptPhieuChamSocBase
│   ├── rptPhieuChamSocC1
│   ├── rptPhieuChamSocC23
│   ├── ReportTableBuilder
│   └── ReportValueRenderer
│
└── CsCareDemo.Tests
    ├── SqlTestCases
    ├── JsonPayloadTests
    ├── PrintPagingTests
    └── FormMappingTests
```

### 2.2 Form `frmMain`
Màn hình menu demo:
*   Bệnh nhân / đợt điều trị.
*   Phiếu chăm sóc.
*   In phiếu.
*   Báo cáo.
*   Danh mục cấu hình.
*   Nhật ký xử lý.
*   Kiểm tra kết nối database.
### 2.3 Form `frmBenhNhan`
Mục đích: chọn dữ liệu nền trước khi vào phiếu.
*   Tìm theo `mabn`, họ tên.
*   Hiển thị bệnh nhân từ `current.dmbenhnhan`.
*   Hiển thị đợt điều trị từ `current.qtdieutri`.
*   Cột: mã BN, họ tên, ngày sinh, giới tính, `makb`, `maba`, `iddienbien`, khoa, phòng, giường.
*   Nút mở danh sách phiếu chăm sóc của đợt được chọn.
### 2.4 Form `frmPhieuChamSocList`
Mục đích: quản lý danh sách phiếu.

Bộ lọc:
*   `mabn`.
*   `makb`.
*   `maba`.
*   `iddienbien`.
*   Loại phiếu: Cấp 1 / Cấp 2-3.
*   Từ ngày / đến ngày.
*   Khoa.
*   Trạng thái: nháp, đã ký, đã khóa, đã xóa mềm.

Nút:
*   Tạo phiếu mới.
*   Mở xem/sửa.
*   Nhân bản phiếu sang ngày mới.
*   Xóa mềm.
*   Khóa phiếu.
*   Xem JSON.
*   Chọn in.
*   Xuất danh sách Excel nếu DevExpress hỗ trợ trong bản cài đặt.
### 2.5 Form `frmPhieuChamSocEdit`
Bố cục:

```plain
[Header bệnh nhân và đợt điều trị]
[Thông tin chung phiếu]
[Thanh công cụ cột thời điểm]
[Grid động: dòng = chỉ tiêu, cột = thời điểm]
[Tab chẩn đoán ĐD / ghi chú / mã hóa / JSON]
[ Nút Lưu ] [ Lưu và khóa ] [ Xem trước ] [ Đóng ]
```

Tính năng bắt buộc:
*   Sinh dòng từ `cs_dm_chitieu`.
*   Sinh editor theo `kieunhap`.
*   Thêm, sửa, xóa cột thời điểm trong bộ nhớ.
*   Copy cột trước.
*   Copy/paste nhiều ô kiểu Excel.
*   Nhập mã hóa theo nhóm `T`, `XN`, `CLS`, `C`, `TV`.
*   Lưu atomic bằng một payload JSONB.
*   Mở lại phiếu và dựng lại đúng dữ liệu.
*   Không cho sửa phiếu đã khóa nếu không có quyền mở khóa.
### 2.6 Form `frmPhieuJsonViewer`
Form này rất quan trọng cho giai đoạn demo:
*   Tab JSON gửi vào function.
*   Tab JSON trả về từ function.
*   Tab cấu hình form.
*   Tab lỗi validate.
*   Nút copy JSON.
*   Nút lưu JSON ra file để test report độc lập.
*   Nút nạp JSON từ file để in mà không cần mở form nhập.
### 2.7 Form `frmPhieuPrintSelect`
Luồng chọn in:

1. Chọn bệnh nhân/đợt điều trị.
2. Chọn ngày hoặc khoảng ngày.
3. Hiển thị các phiếu và các cột thời điểm.
4. Chọn một hoặc nhiều phiếu.
5. Chọn số cột tối đa theo cấu hình loại phiếu.
6. Preview.
7. In hoặc xuất PDF.

**Không có ô nhập** **`toso`****.** Tờ được sinh bởi report engine.
### 2.8 Form `frmBaoCaoChamSoc`
Báo cáo theo:
*   Ngày.
*   Tháng/năm.
*   Bệnh nhân.
*   Đợt điều trị.
*   Khoa.
*   Nhân viên.
*   Loại phiếu.
*   Mã chỉ tiêu.
*   Mã can thiệp.

Các màn hình báo cáo đầu tiên:

1. Danh sách phiếu theo ngày.
2. Số cột chăm sóc theo ngày/khoa.
3. Số lượt mã hóa theo nhóm `T`, `CLS`, `C`, `TV`.
4. Bảng chỉ số sinh tồn theo thời điểm.
5. Lịch sử thao tác phiếu.

* * *
## 3\. Kiến trúc dữ liệu và diagram
### 3.1 Diagram tổng quát

```plain
current.dmbenhnhan
       │ mabn
       ├──────────────┐
current.qtdieutri    │
(mabn, makb, maba,   │
 iddienbien)         │
       │             │
       └──────► cs_phieuchamsoc
                 (idchamsoc, mabn, makb, maba, iddienbien)
                         │ 1
                         │
                         │ n
                 cs_phieuchamsoc_ct
                 (1 dòng = 1 thời điểm)
                         │
          ┌──────────────┼──────────────┐
          │              │              │
   cs_dm_nhom     cs_dm_chitieu    cs_dm_mahoa
   nhóm phiếu     dòng chỉ tiêu    mã can thiệp
          │              │              │
          └──────► cs_dm_giatri ◄──────┘
                   danh mục chọn

cs_phieuchamsoc_log  ◄── log tạo/sửa/xóa/khóa/in/lỗi
```

### 3.2 Quy tắc đặt tên
*   `cs_` bắt buộc cho toàn bộ bảng mới.
*   Bảng danh mục: `cs_dm_...`.
*   Bảng nghiệp vụ: `cs_phieuchamsoc`, `cs_phieuchamsoc_ct`.
*   Bảng log: `cs_log_...`.
*   Function: `current.cs_...`.
*   Index: `ix_cs_...`.
*   Constraint: `ck_cs_...`, `uq_cs_...`.

* * *
## 4\. Thiết kế bảng dữ liệu
> Các bảng dưới đây là bản demo. Khi ráp vào hệ thống thật, có thể bổ sung cột bằng script migration idempotent mà không phá dữ liệu hiện có.
### 4.1 BẢNG 01: `current.cs_dm_nhom`
**Mục tiêu:** các nhóm hiển thị ở cột thứ nhất của phiếu. Có tự tham chiếu để hỗ trợ nhóm cha/con nhiều cấp.

| Cột | Kiểu | Cho phép null | Ý nghĩa |
| ---| ---| ---| --- |
| `id` | `bigserial` | không | khóa kỹ thuật |
| `maso` | `varchar(40)` | không | mã ổn định, không đổi vì dùng trong cấu hình |
| `diengiai` | `varchar(300)` | không | tên nhóm in trên phiếu |
| `maso_cha` | `varchar(40)` | có | nhóm cha, null nếu nhóm gốc |
| `thutu` | `int` | không | thứ tự hiển thị |
| `lienthong` | `jsonb` | không | mã liên thông nhiều hệ thống |
| `xoa` | `smallint` | không | 0 sử dụng, 1 đã xóa |
| `ngaytao` | `timestamp` | không | thời điểm tạo |
| `manvtao` | `varchar(30)` | có | nhân viên tạo |

### 4.2 BẢNG 02: `current.cs_dm_chitieu`
**Mục tiêu:** mỗi dòng nhập liệu của phiếu. Đây là bảng quyết định dòng nào xuất hiện, nhập kiểu gì và áp dụng cho phiếu nào.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `id` | `bigserial` | khóa kỹ thuật |
| `maso` | `varchar(60)` | mã ổn định, là key trong JSONB |
| `manhom` | `varchar(40)` | nhóm thuộc BẢNG 01 |
| `maso_cha` | `varchar(60)` | chỉ tiêu cha nếu cần cấp hiển thị phụ |
| `diengiai` | `varchar(500)` | tên chỉ tiêu |
| `kieunhap` | `varchar(20)` | `SO`, `TEXT`, `MEMO`, `DM`, `DM_TEXT`, `BOOL`, `TINH` |
| `type_dm` | `varchar(60)` | loại danh mục trong BẢNG 03 |
| `chon_nhieu` | `boolean` | cho phép nhiều giá trị |
| `donvi` | `varchar(50)` | đơn vị in cạnh nhãn |
| `gt_min` | `numeric(14,4)` | giá trị nhỏ nhất |
| `gt_max` | `numeric(14,4)` | giá trị lớn nhất |
| `batbuoc` | `boolean` | bắt buộc nhập hay không |
| `congthuc` | `text` | công thức nếu là `TINH` |
| `apdung` | `jsonb` | ví dụ `{\"CS_C1\":40,\"CS_C23\":60}` |
| `lienthong` | `jsonb` | mã BYT, LIS, FHIR... |
| `xoa` | `smallint` | 0 sử dụng, 1 đã xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

### 4.3 BẢNG 03: `current.cs_dm_giatri`
**Mục tiêu:** danh mục lựa chọn dùng chung.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `id` | `bigserial` | khóa kỹ thuật |
| `type` | `varchar(60)` | nhóm danh mục: `TRIGIAC`, `OXY`, `BRADEN`, `LOAIPHIEU`... |
| `maso` | `varchar(60)` | mã lựa chọn |
| `diengiai` | `varchar(500)` | nhãn hiển thị/in |
| `thuoctinh` | `jsonb` | điểm số, cấu hình layout, tham số |
| `lienthong` | `jsonb` | mã liên thông |
| `thutu` | `int` | thứ tự |
| `xoa` | `smallint` | 0 dùng, 1 xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

### 4.4 BẢNG 04: `current.cs_dm_mahoa`
**Mục tiêu:** danh mục mã hóa cho phần **II. Nội dung mã hóa đang thực hiện**.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `id` | `bigserial` | khóa kỹ thuật |
| `nhom` | `varchar(20)` | `T`, `XN`, `CLS`, `C`, `TV`, `PCCS` |
| `maso` | `varchar(60)` | mã trong nhóm |
| `diengiai` | `text` | nội dung mã |
| `lienthong` | `jsonb` | mã liên thông |
| `thutu` | `int` | thứ tự in |
| `xoa` | `smallint` | 0 dùng, 1 xóa |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `manvtao` | `varchar(30)` | người tạo |

### 4.5 BẢNG 05: `current.cs_phieuchamsoc`
**Mục tiêu:** quản lý `idchamsoc`, thông tin chung của một lần chăm sóc/diễn biến và trạng thái nghiệp vụ.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `idchamsoc` | `bigserial` | khóa chính phiếu |
| `mabn` | `varchar(30)` | mã bệnh nhân |
| `makb` | `varchar(30)` | mã khám/đợt điều trị |
| `maba` | `varchar(40)` | mã bệnh án |
| `iddienbien` | `bigint` | lấy từ `current.qtdieutri` |
| `maloai` | `varchar(30)` | `CS_C1` hoặc `CS_C23` |
| `ngaychamsoc` | `date` | ngày nghiệp vụ của phiếu |
| `hanhchinh` | `jsonb` | snapshot tên BN, khoa, phòng, giường, chẩn đoán, MS |
| `thongtinchung` | `jsonb` | dị ứng, cân nặng header, ghi chú, bàn giao |
| `chandoandd` | `jsonb` | chẩn đoán ĐD, mục tiêu, kết quả |
| `manvtao` | `varchar(30)` | nhân viên tạo |
| `manvky` | `varchar(30)` | nhân viên ký theo quy trình sau này |
| `trangthai` | `smallint` | 0 nháp, 1 đã lưu, 2 đã ký, 3 đã khóa |
| `xoa` | `smallint` | 0 sử dụng, 1 đã xóa mềm |
| `thangkt` | `smallint` | tháng kiểm tra/truy vấn theo logic hệ thống |
| `namkt` | `smallint` | năm kiểm tra/truy vấn |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `ngaysua` | `timestamp` | lần sửa cuối |
| `nguoisua` | `varchar(30)` | tài khoản sửa cuối |

### 4.6 BẢNG 06: `current.cs_phieuchamsoc_ct`
**Mục tiêu:** một dòng là một cột thời điểm trên phiếu. Toàn bộ chỉ tiêu của thời điểm nằm trong `giatri jsonb`.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `id` | `bigserial` | khóa kỹ thuật |
| `idchamsoc` | `bigint` | liên kết BẢNG 05 |
| `mabn` | `varchar(30)` | lặp để truy vấn nhanh |
| `makb` | `varchar(30)` | lặp để truy vấn nhanh |
| `maba` | `varchar(40)` | lặp để truy vấn nhanh |
| `iddienbien` | `bigint` | lặp để truy vấn theo diễn biến |
| `thutu` | `smallint` | thứ tự cột trong phiếu |
| `ngay` | `date` | ngày của cột thời điểm |
| `gio` | `time` | giờ của cột thời điểm |
| `manv` | `varchar(30)` | nhân viên thực hiện |
| `tennv_snapshot` | `varchar(300)` | tên in tại thời điểm nhập |
| `giatri` | `jsonb` | key là mã BẢNG 02, value là dữ liệu |
| `mahoa` | `jsonb` | mã `T/XN/CLS/C/TV` và nội dung tự do |
| `xoa` | `smallint` | 0 sử dụng, 1 xóa mềm |
| `thangkt` | `smallint` | tháng truy vấn |
| `namkt` | `smallint` | năm truy vấn |
| `ngaytao` | `timestamp` | thời điểm tạo |
| `ngaysua` | `timestamp` | lần sửa cuối |

### 4.7 BẢNG 07: `current.cs_log_xuly`
**Mục tiêu:** audit toàn bộ bước xử lý.

| Cột | Kiểu | Ý nghĩa |
| ---| ---| --- |
| `id` | `bigserial` | khóa log |
| `idchamsoc` | `bigint` | phiếu liên quan, có thể null khi lỗi trước khi tạo |
| `hanhdong` | `varchar(40)` | OPEN, INSERT, UPDATE, DELETE\_SOFT, LOCK, UNLOCK, PRINT, EXPORT, ERROR |
| `buoc` | `varchar(60)` | FORM, FUNCTION, REPORT, DATABASE... |
| `payload` | `jsonb` | dữ liệu request hoặc snapshot |
| `ketqua` | `varchar(20)` | SUCCESS / ERROR |
| `loi` | text | nội dung lỗi |
| `manv` | `varchar(30)` | người thao tác |
| `thoigian` | `timestamp` | thời điểm |

### 4.8 Bảng demo dữ liệu nền
Nếu database demo chưa có các bảng thật, tạo tối thiểu:
*   `current.dmbenhnhan`: `mabn`, `hoten`, `ngaysinh`, `gioitinh`.
*   `current.qtdieutri`: `mabn`, `makb`, `maba`, `iddienbien`, `makhoa`, `tenkhoa`, `phong`, `giuong`, `ngayvaovien`, `chandoan`.
*   `current.dmnhanvien`: `manv`, `holot`, `ten`, `taikhoan`, `hocham`.

Các bảng demo nền phải có comment ghi rõ: **chỉ dùng khi database đích chưa có bảng tương ứng; khi ráp thật phải map sang schema hiện có, không tạo trùng.**

* * *
## 5\. Index và quy tắc truy vấn
### 5.1 Index bắt buộc

```sql
CREATE INDEX ix_cs_phieu_lookup
ON current.cs_phieuchamsoc (mabn, makb, maba, iddienbien, ngaychamsoc DESC)
WHERE xoa = 0;

CREATE INDEX ix_cs_phieu_month
ON current.cs_phieuchamsoc (namkt, thangkt, ngaychamsoc, mabn)
WHERE xoa = 0;

CREATE INDEX ix_cs_ct_lookup
ON current.cs_phieuchamsoc_ct
(idchamsoc, mabn, makb, maba, iddienbien, ngay, gio, thutu)
WHERE xoa = 0;

CREATE INDEX ix_cs_ct_month
ON current.cs_phieuchamsoc_ct (namkt, thangkt, ngay, mabn, idchamsoc)
WHERE xoa = 0;

CREATE INDEX ix_cs_ct_giatri
ON current.cs_phieuchamsoc_ct USING gin (giatri jsonb_path_ops)
WHERE xoa = 0;

CREATE INDEX ix_cs_ct_mahoa
ON current.cs_phieuchamsoc_ct USING gin (mahoa jsonb_path_ops)
WHERE xoa = 0;

CREATE UNIQUE INDEX uq_cs_ct_time
ON current.cs_phieuchamsoc_ct (idchamsoc, ngay, gio)
WHERE xoa = 0;
```

### 5.2 Thứ tự điều kiện trong function
Function phải lọc theo thứ tự có lợi cho index:

1. `xoa = 0`.
2. `mabn`.
3. `makb`.
4. `maba`.
5. `iddienbien`.
6. `ngay` hoặc `namkt/thangkt`.
7. `maloai` hoặc mã chỉ tiêu.

Không cast cột indexed trong điều kiện nếu tránh được. Tính `thangkt`, `namkt` lúc ghi bằng `EXTRACT`, không tính lại trong WHERE.

* * *
## 6\. Quy tắc tạo bảng và migration idempotent
### 6.1 Nguyên tắc cột tạm
Mỗi script tạo bảng phải:

1. `CREATE TABLE IF NOT EXISTS` với cột tạm `_cs_init`.
2. `ALTER TABLE ... ADD COLUMN IF NOT EXISTS` từng cột.
3. Tạo index/constraint sau khi đủ cột.
4. Xóa cột tạm bằng `ALTER TABLE ... DROP COLUMN IF EXISTS _cs_init`.
5. Chạy được nhiều lần.
6. Không tự động xóa cột thật.
7. Không tự động đổi kiểu dữ liệu cột đang có.
8. Mọi thay đổi nguy hiểm phải có migration version riêng.
### 6.2 Mẫu script

```sql
CREATE SCHEMA IF NOT EXISTS current;

CREATE TABLE IF NOT EXISTS current.cs_phieuchamsoc (
    _cs_init smallint
);

ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS idchamsoc bigserial;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS mabn varchar(30);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS makb varchar(30);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS maba varchar(40);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS iddienbien bigint;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS maloai varchar(30);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS ngaychamsoc date;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS hanhchinh jsonb DEFAULT '{}'::jsonb;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS thongtinchung jsonb DEFAULT '{}'::jsonb;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS chandoandd jsonb DEFAULT '[]'::jsonb;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS manvtao varchar(30);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS manvky varchar(30);
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS trangthai smallint DEFAULT 0;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS xoa smallint DEFAULT 0;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS thangkt smallint;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS namkt smallint;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS ngaytao timestamp DEFAULT now();
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS ngaysua timestamp;
ALTER TABLE current.cs_phieuchamsoc ADD COLUMN IF NOT EXISTS nguoisua varchar(30);

ALTER TABLE current.cs_phieuchamsoc DROP COLUMN IF EXISTS _cs_init;
```

**Lưu ý cho agent:** `ADD COLUMN IF NOT EXISTS idchamsoc bigserial` chỉ là mẫu định hướng. Khi bảng đã có dữ liệu, cần migration riêng để bổ sung sequence/default/primary key an toàn, kiểm tra dữ liệu trùng trước khi tạo constraint.
### 6.3 Version migration
Tạo bảng `current.cs_schema_version`:

| version | script | applied\_at | checksum |
| ---| ---| ---| --- |
| 1 | `001_cs_base.sql` | timestamp | checksum |
| 2 | `002_cs_index.sql` | timestamp | checksum |
| 3 | `003_cs_seed.sql` | timestamp | checksum |
| 4 | `004_cs_function.sql` | timestamp | checksum |
| 5 | `005_cs_demo_data.sql` | timestamp | checksum |

App demo có nút kiểm tra version database khi khởi động và hiển thị script còn thiếu.

* * *
## 7\. Dữ liệu mẫu bắt buộc
### 7.1 Bệnh nhân demo

| mabn | hoten | ngaysinh | gioitinh |
| ---| ---| ---| --- |
| `63408` | Trịnh Ngọc Linh Đan | `2023-05-27` | Nữ |
| `163907` | Dương Trọng Phú | `2026-04-09` | Nam |

### 7.2 Đợt điều trị demo

| mabn | makb | maba | iddienbien | khoa | phòng | giường |
| ---| ---| ---| ---| ---| ---| --- |
| `63408` | `KB_DEMO_001` | `010307/26` | `88123` | Nội Tổng Hợp | Buồng 413 | H029 |
| `163907` | `KB_DEMO_002` | `022580/26` | `88124` | HSTC và Chống độc | Buồng 1 | H014 |

### 7.3 Nhân viên demo

| manv | holot | ten | taikhoan | hocham |
| ---| ---| ---| ---| --- |
| `DD0123` | Nguyễn Dương Hồng | Như | `nhunhu` | CN ĐD |
| `DD0124` | Nguyễn Huỳnh | Hương | `huongnh` | ĐD |
| `DD0125` | Phan Thị Bích | Ngọc | `bichngoc` | ĐD CĐ |
| `DD0126` | Vũ Thị | Manh | `manhvu` | CN ĐD |
| `DD0127` | Nguyễn Thị Mỹ | Ý | `myy` | CĐ ĐD |

### 7.4 Danh mục nhóm mẫu

| maso | diengiai | maso\_cha | thutu |
| ---| ---| ---| --- |
| `SINHTON` | Chỉ số sinh tồn, sinh trắc | null | 10 |
| `TOANTHAN` | Toàn thân | null | 20 |
| `HOHAP` | Hô hấp | null | 30 |
| `HOHAP_MAY` | Thở máy | `HOHAP` | 31 |
| `HOHAP_OXY` | Thở oxy | `HOHAP` | 32 |
| `TUANHOAN` | Tuần hoàn | null | 40 |
| `DINHDUONG` | Dinh dưỡng | null | 50 |
| `TDKHAC` | Theo dõi khác | null | 60 |
| `CANTHIEP` | Can thiệp điều dưỡng | null | 70 |

### 7.5 Chỉ tiêu mẫu

| maso | manhom | diengiai | kieunhap | type\_dm | apdung |
| ---| ---| ---| ---| ---| --- |
| `VS_MACH` | `SINHTON` | Mạch | `SO` | null | `CS_C1`, `CS_C23` |
| `VS_NHIETDO` | `SINHTON` | Nhiệt độ | `SO` | null | `CS_C1`, `CS_C23` |
| `VS_HUYETAP` | `SINHTON` | Huyết áp | `TEXT` | null | `CS_C1`, `CS_C23` |
| `VS_NHIPTHO` | `SINHTON` | Nhịp thở | `SO` | null | `CS_C1`, `CS_C23` |
| `VS_SPO2` | `SINHTON` | SpO₂ | `SO` | null | `CS_C1`, `CS_C23` |
| `VS_CANNANG` | `SINHTON` | Cân nặng | `SO` | null | `CS_C23` |
| `VS_BMI` | `SINHTON` | BMI | `TINH` | null | `CS_C23` |
| `ND_TONGQUAT` | `NHANDINH` | Nhận định theo dõi | `MEMO` | null | `CS_C23` |
| `TT_TRIGIAC` | `TOANTHAN` | Tri giác AVPU | `DM` | `TRIGIAC` | cả hai |
| `TT_DANIEM` | `TOANTHAN` | Da, niêm mạc | `DM` | `DANIEM` | cả hai |
| `HH_OXY` | `HOHAP_OXY` | Canula/Mask/HFNC | `DM` | `OXY` | cả hai |
| `HH_LITPHUT` | `HOHAP_OXY` | Lít/phút | `SO` | null | cả hai |
| `TH_MACHTC` | `TUANHOAN` | Tính chất mạch | `DM` | `MACHTC` | cả hai |
| `DD_CHEDOAN` | `DINHDUONG` | Chế độ ăn | `DM` | `CHEDOAN` | cả hai, nhiều lựa chọn |
| `TD_BRADEN` | `TDKHAC` | Theo dõi loét BRADEN | `DM` | `BRADEN` | cả hai |
| `TD_MORSE` | `TDKHAC` | Nguy cơ té ngã MORSE | `DM` | `MORSE` | cả hai |
| `CT_DIEUDUONG` | `CANTHIEP` | Can thiệp điều dưỡng | `MEMO` | null | Cấp 2-3 |

### 7.6 Một cột chăm sóc mẫu dạng JSONB

```json
{
  "idchamsoc": 1001,
  "thutu": 1,
  "ngay": "2026-03-31",
  "gio": "07:00",
  "manv": "DD0123",
  "tennv_snapshot": "CN ĐD Nguyễn Dương Hồng Như",
  "giatri": {
    "ND_TONGQUAT": "bé tỉnh môi hồng chi ấm thở đều mạch quay rõ bụng mềm ho, sổ mũi chưa ghi nhận dị ứng",
    "VS_MACH": 134,
    "VS_NHIETDO": 37.5,
    "VS_HUYETAP": "",
    "VS_NHIPTHO": 32,
    "VS_SPO2": 98,
    "TT_DANIEM": "HONG",
    "TT_TRIGIAC": "TINHTAO",
    "HH_OXY": "CANULA",
    "HH_LITPHUT": 1,
    "TH_MACHTC": "DEU",
    "DD_CHEDOAN": ["CHAO", "SUA"],
    "TD_BRADEN": "KHONG",
    "TD_MORSE": "THAP",
    "CT_DIEUDUONG": "lau mát tích cực"
  },
  "mahoa": {
    "T": ["1"],
    "C": ["C2", "C3", "C7", "C13", "C121"],
    "TV": ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"]
  }
}
```

### 7.7 Dữ liệu 10 cột để test tự tách tờ
Tạo 10 dòng trong `cs_phieuchamsoc_ct` cho cùng `idchamsoc` hoặc nhóm phiếu theo ngày theo đúng dữ liệu demo:

```plain
07:00, 08:00, 09:00, 10:00,
11:00, 12:00, 13:00, 14:00,
15:00, 16:00
```

Với cấu hình `socot_in = 4`:
*   Tờ sinh ra trong report: nhóm 1 gồm cột 1-4.
*   Tờ tiếp theo: cột 5-8.
*   Tờ cuối: cột 9-10.
*   Không ghi `toso` vào BẢNG 05 hoặc BẢNG 06.
*   Tờ chỉ tồn tại trong kết quả preview/PDF.
*   Nếu có nhiều ngày, sort theo `ngay, gio`, tách theo ngày trước rồi chia nhóm cột theo cấu hình.

* * *
## 8\. PostgreSQL functions
### 8.1 Function cấu hình
`current.cs_get_cauhinh(maloai)` trả về:

```json
{
  "loai": {"maso":"CS_C23", "ms":"38/BV2", "socot_in":4, "layout":"C23"},
  "nhom": [],
  "chitieu": [],
  "giatri": {},
  "mahoa": {}
}
```

Function phải lọc `xoa = 0`, chỉ lấy chỉ tiêu có `apdung ? maloai`, sắp theo thứ tự trong `apdung`.
### 8.2 Function lưu toàn bộ phiếu
`current.cs_luu_phieuchamsoc(p_payload jsonb, p_mode varchar, p_manv varchar)`.

`p_mode` tối thiểu:
*   `INSERT`: tạo phiếu mới.
*   `UPDATE`: cập nhật phiếu và thay các dòng chi tiết trong transaction.
*   `SAVE`: tự nhận biết insert/update.
*   `LOCK`: chỉ khóa phiếu, không sửa dữ liệu.
*   `UNLOCK`: mở khóa theo quyền.
*   `DELETE_SOFT`: xóa mềm.
*   `UPDATE_HEADER`: chỉ cập nhật `thongtinchung`, không đụng cột thời điểm.

Thứ tự xử lý:

1. Kiểm tra `p_mode` hợp lệ.
2. Kiểm tra `mabn`, `makb`, `maba`, `iddienbien`, `maloai`.
3. Lấy cấu hình loại phiếu.
4. Khóa bản ghi `cs_phieuchamsoc` bằng `FOR UPDATE`.
5. Kiểm tra `xoa` và `trangthai`.
6. Validate cột ngày/giờ không trùng.
7. Validate key JSONB có tồn tại trong `cs_dm_chitieu`.
8. Validate kiểu dữ liệu, min/max, danh mục, mã hóa.
9. Ghi header.
10. Xóa mềm hoặc thay thế các dòng chi tiết trong transaction tùy mode.
11. Ghi `thangkt`, `namkt`.
12. Ghi `cs_log_xuly`.
13. Commit hoặc rollback toàn bộ.
### 8.3 Function danh sách
`current.cs_ds_phieuchamsoc(p_mabn, p_makb, p_maba, p_iddienbien, p_tungay, p_denngay, p_maloai)`.

Bắt buộc có điều kiện:

```sql
WHERE xoa = 0
  AND mabn = p_mabn
  AND (p_makb IS NULL OR makb = p_makb)
  AND (p_maba IS NULL OR maba = p_maba)
  AND (p_iddienbien IS NULL OR iddienbien = p_iddienbien)
```

### 8.4 Function chi tiết JSONB
`current.cs_get_phieuchamsoc(p_idchamsoc)` trả về:

```json
{
  "phieu": {},
  "cot": [],
  "cauhinh": {},
  "mahoa_hienthi": [],
  "log_gan_nhat": []
}
```

### 8.5 Function khóa/xóa mềm
Không dùng update trực tiếp từ WinForms. Tất cả đi qua function để kiểm tra quyền và ghi log:
*   `current.cs_lock_phieu(idchamsoc, manv)`.
*   `current.cs_unlock_phieu(idchamsoc, manv)`.
*   `current.cs_delete_soft_phieu(idchamsoc, manv, lydo)`.
### 8.6 Function báo cáo
*   `current.cs_rpt_ds_phieu(tungay, denngay, mabn, makhoa, maloai)`.
*   `current.cs_rpt_soluong_mahoa(tungay, denngay, nhommahoa)`.
*   `current.cs_rpt_chisinhhieu(tungay, denngay, mabn, machitieu)`.
*   `current.cs_rpt_audit(tungay, denngay, idchamsoc, manv)`.

Các function báo cáo chỉ đọc, luôn lọc `xoa = 0` và dùng index tháng/ngày.

* * *
## 9\. Form động: cách triển khai
### 9.1 Nạp metadata
Khi mở `frmPhieuChamSocEdit`:

1. Gọi `cs_get_cauhinh(maloai)`.
2. Deserialize bằng Newtonsoft.Json.
3. Tạo dictionary `Dictionary<string, ChiTieuConfig>`.
4. Tạo dictionary danh mục theo `type`.
5. Tạo dictionary mã hóa theo `nhom`.
6. Lấy chi tiết phiếu nếu là chế độ sửa.
### 9.2 Dựng GridControl
Cấu trúc DataTable:

```plain
MASO       hidden
MANHOM     hidden
NHOMHIEN   visible/group
TENDONG    fixed left
C1, C2...  cột thời điểm động
```

`GridView.CustomRowCellEdit` chọn editor theo `kieunhap`:

| kieunhap | Editor |
| ---| --- |
| `SO` | `RepositoryItemSpinEdit` |
| `TEXT` | `RepositoryItemTextEdit` |
| `MEMO` | `RepositoryItemMemoExEdit` |
| `DM` | `RepositoryItemLookUpEdit` hoặc `RepositoryItemCheckedComboBoxEdit` |
| `DM_TEXT` | Combo + nhập chữ tự do |
| `BOOL` | `RepositoryItemCheckEdit` |
| `TINH` | Text readonly, tính từ dữ liệu |

### 9.3 Xử lý JSONB
Khi thay đổi ô:
*   Không ghi DB ngay từng ô.
*   Chỉ cập nhật DataTable/DTO trong bộ nhớ.
*   Khi bấm Lưu, gom mỗi cột thành một `JObject giatri`.
*   Gom mã hóa thành `JObject mahoa`.
*   Gửi cả header + danh sách cột trong một payload.
*   Sau khi function trả về thành công, nạp lại từ DB để kiểm tra round-trip.
### 9.4 CRUD
*   Create: `p_mode = INSERT`.
*   Read: `cs_get_phieuchamsoc`.
*   Update: `p_mode = UPDATE`.
*   Delete: `p_mode = DELETE_SOFT`.
*   Lock: `p_mode = LOCK`.
*   Unlock: `p_mode = UNLOCK`.
### 9.5 Log ở Form
Mỗi thao tác gọi `WriteClientLog` hoặc function log:
*   `FORM_OPEN`.
*   `NEW_CLICK`.
*   `COLUMN_ADD`.
*   `COLUMN_COPY`.
*   `SAVE_CLICK`.
*   `SAVE_SUCCESS`.
*   `SAVE_ERROR`.
*   `LOCK_CLICK`.
*   `PRINT_CLICK`.
*   `EXPORT_PDF`.

Không log mật khẩu. Với payload lớn, có thể log hash + phần metadata và giữ JSON đầy đủ trong log database theo cấu hình.

* * *
## 10\. Report in ấn động
### 10.1 Nguyên tắc
Report nhận hai nguồn:

1. Dữ liệu database qua `cs_get_phieuchamsoc`.
2. File JSON độc lập qua `frmPhieuJsonViewer` để test report không cần form/database.

Report không biết chi tiết bảng. Report chỉ biết:

```plain
PhieuModel
CauHinhLoaiPhieu
DanhSachChiTieu
DanhSachCotThoiDiem
DanhSachMaHoa
```

### 10.2 Chuẩn bị dữ liệu in

```plain
Load JSON
  ↓
Load cấu hình loại phiếu
  ↓
Sort cột theo ngay, gio
  ↓
Group cột theo ngày
  ↓
Lấy socot_in từ cấu hình
  ↓
Chunk mỗi nhóm thành socot_in cột
  ↓
Mỗi chunk tạo một logical page
  ↓
Render header + matrix + mã hóa + ký tên
```

### 10.3 Quy tắc tự tách tờ
*   Không có cột `toso` trong database.
*   Không sinh số tờ khi lưu.
*   `toso` chỉ là số thứ tự trong danh sách page của report.
*   Cấu hình loại phiếu lưu trong BẢNG 03, ví dụ `socot_in = 4`.
*   Sort cột theo `ngay`, `gio`, `thutu`.
*   Nếu khác ngày: kết thúc nhóm ngày hiện tại, bắt đầu nhóm ngày mới.
*   Trong từng ngày, chia cột thành các nhóm tối đa `socot_in`.
*   Với 10 cột trong cùng ngày và `socot_in=4`: 3 tờ.
*   Nếu 10 cột trải qua 2 ngày: mỗi ngày chia riêng, không trộn cột giữa hai ngày.
### 10.4 Layout Cấp 2-3

```plain
A4 landscape
┌──────────────────────────────────────────────┬──────────┐
│ header bệnh nhân                             │ thông tin│
├─────────┬──────────────┬────┬────┬────┬──────┤ chẩn đoán│
│ nhóm    │ chỉ tiêu     │ C1 │ C2 │ C3 │ C4   │ ĐD/mã hóa│
│         │              │    │    │    │      │ ghi chú  │
└─────────┴──────────────┴────┴────┴────┴──────┴──────────┘
```

### 10.5 Layout Cấp 1

```plain
A4 landscape
┌────────────── header bệnh nhân / ngày chăm sóc ──────────────┐
├─────────┬──────────────┬────┬────┬────┬────┬────┬────┬──────┤
│ nhóm    │ chỉ tiêu     │ C1 │ C2 │ C3 │ C4 │ C5 │ C6 │ Cn   │
├─────────┴──────────────┴────┴────┴────┴────┴────┴────┴──────┤
│ can thiệp / nội dung mã hóa / ký tên                         │
└───────────────────────────────────────────────────────────────┘
```

### 10.6 Class report
*   `rptPhieuChamSocBase`: header, footer, page setup.
*   `rptPhieuChamSocC1`: layout Cấp 1.
*   `rptPhieuChamSocC23`: layout Cấp 2-3.
*   `ReportTableBuilder`: tạo `XRTable`, row/cell, merge nhóm.
*   `ReportValueRenderer`: mã danh mục → diễn giải, số → format, JSON object → mã + text.
*   `ReportPagingService`: sort, group ngày, chunk cột, sinh số tờ runtime.
*   `ReportJsonLoader`: nhận JSON từ database hoặc file.
### 10.7 Test report độc lập
Tạo thư mục:

```plain
DemoData/ReportJson/
├── c23_010307_26_20260331.json
├── c1_022580_26_20260722.json
└── c23_10columns.json
```

Form chọn file JSON → chọn loại report → preview. Nếu report chạy đúng từ file, mới kết nối function database.

* * *
## 11\. Form báo cáo
### 11.1 Báo cáo danh sách phiếu
Bộ lọc ngày tháng dùng `DateEdit`:
*   Từ ngày.
*   Đến ngày.
*   Khoa.
*   Bệnh nhân.
*   Loại phiếu.
*   Trạng thái.

Grid hiển thị:
*   Ngày.
*   Mã BN/họ tên.
*   MABA.
*   Diễn biến.
*   Loại phiếu.
*   Số cột.
*   Nhân viên tạo.
*   Trạng thái.
### 11.2 Báo cáo chỉ tiêu
Chọn:
*   Khoảng ngày.
*   Bệnh nhân.
*   Chỉ tiêu `VS_MACH`, `VS_NHIETDO`, `VS_SPO2`...

Hiển thị dạng bảng:

```plain
Ngày giờ | BN | Phiếu | Chỉ tiêu | Giá trị | Nhân viên
```

### 11.3 Báo cáo mã hóa
Hiển thị:

```plain
Ngày | Nhóm mã | Mã | Diễn giải | Số lượt | Khoa | Nhân viên
```

### 11.4 Báo cáo audit
Lọc theo ngày, phiếu, nhân viên, hành động. Có thể mở payload JSON của một lần lưu để điều tra lỗi.

* * *
## 12\. Kế hoạch triển khai theo giai đoạn cho agents
### Giai đoạn 1: khởi tạo solution
- [ ] Tạo solution và các project.
- [ ] Cấu hình target .NET Framework 4.5.
- [ ] Thêm Npgsql 2.2.3.
- [ ] Thêm DevExpress 17.1 từ bộ cài tại máy phát triển.
- [ ] Thêm Newtonsoft.Json 13.0.3.
- [ ] Tạo config connection string.
- [ ] Tạo logger file và logger database.
- [ ] Tạo màn hình kiểm tra kết nối.

**Đầu ra:** app mở được, test connection thành công.
### Giai đoạn 2: database migration
- [ ] Tạo schema `current` nếu chưa có.
- [ ] Tạo `cs_schema_version`.
- [ ] Viết `001_cs_base.sql` cho 7 bảng.
- [ ] Viết script cột tạm + `ADD COLUMN IF NOT EXISTS`.
- [ ] Viết comment cho bảng/cột.
- [ ] Viết index partial theo `xoa=0`.
- [ ] Kiểm tra index bằng `EXPLAIN ANALYZE`.
- [ ] Viết script rollback chỉ cho môi trường demo.

**Đầu ra:** database trắng chạy migration không lỗi, chạy lần hai không lỗi.
### Giai đoạn 3: seed dữ liệu
- [ ] Seed 2 bệnh nhân.
- [ ] Seed 2 đợt điều trị, có `iddienbien` từ `qtdieutri`.
- [ ] Seed 5 nhân viên.
- [ ] Seed nhóm BẢNG 01.
- [ ] Seed chỉ tiêu BẢNG 02.
- [ ] Seed danh mục BẢNG 03.
- [ ] Seed mã hóa BẢNG 04.
- [ ] Seed 1 phiếu Cấp 2-3 theo mẫu Linh Đan.
- [ ] Seed 1 phiếu Cấp 1 theo mẫu Dương Trọng Phú.
- [ ] Seed dataset 10 cột để test paging.

**Đầu ra:** có thể mở app và thấy dữ liệu ngay.
### Giai đoạn 4: PostgreSQL functions
- [ ] Viết `cs_get_cauhinh`.
- [ ] Viết `cs_luu_phieuchamsoc`.
- [ ] Viết `cs_ds_phieuchamsoc`.
- [ ] Viết `cs_get_phieuchamsoc`.
- [ ] Viết lock/unlock/delete-soft.
- [ ] Viết report functions.
- [ ] Ghi log trong function.
- [ ] Test transaction rollback.
- [ ] Test key JSONB lạ.
- [ ] Test sai kiểu dữ liệu.
- [ ] Test sai min/max.
- [ ] Test mã hóa không tồn tại.
- [ ] Test trùng ngày giờ.
- [ ] Test phiếu đã khóa.
- [ ] Test filter tháng/năm.

**Đầu ra:** toàn bộ nghiệp vụ database chạy bằng psql trước khi làm form.
### Giai đoạn 5: repository và DTO
- [ ] Tạo DTO header.
- [ ] Tạo DTO cột thời điểm.
- [ ] Tạo DTO cấu hình.
- [ ] Tạo DTO báo cáo.
- [ ] Viết repository gọi function.
- [ ] Viết serializer JSONB.
- [ ] Chuẩn hóa null/DBNull.
- [ ] Test round-trip insert → get → deserialize.

**Đầu ra:** C# gọi được function, không có SQL nghiệp vụ rải trong form.
### Giai đoạn 6: form dữ liệu nền
- [ ] `frmBenhNhan`.
- [ ] Chọn `makb`, `maba`, `iddienbien`.
- [ ] Hiển thị nhân viên đăng nhập.
- [ ] `frmPhieuChamSocList`.
- [ ] Filter theo ngày/tháng.

**Đầu ra:** chọn BN → chọn đợt → thấy danh sách phiếu.
### Giai đoạn 7: form nhập động
- [ ] Nạp cấu hình JSON.
- [ ] Dựng nhóm nhiều cấp.
- [ ] Dựng dòng chỉ tiêu.
- [ ] Sinh editor theo `kieunhap`.
- [ ] Dựng cột ngày/giờ động.
- [ ] Copy cột trước.
- [ ] Copy/paste ô.
- [ ] Nhập mã hóa.
- [ ] Nhập chẩn đoán ĐD.
- [ ] Validate client.
- [ ] Save một payload.
- [ ] Reload và so sánh dữ liệu.
- [ ] Log từng thao tác chính.

**Đầu ra:** nhập được nguyên mẫu 2 PDF bằng form demo.
### Giai đoạn 8: report và in
- [ ] Tạo report từ JSON file trước.
- [ ] Tạo header Cấp 1.
- [ ] Tạo header Cấp 2-3.
- [ ] Dựng bảng runtime.
- [ ] Render danh mục.
- [ ] Render mã hóa.
- [ ] Render chữ ký theo `manv`/tên snapshot, chưa xử lý ảnh ký số.
- [ ] Implement sort ngày giờ.
- [ ] Implement chunk theo `socot_in`.
- [ ] Kiểm tra 10 cột → 3 tờ khi cấu hình 4 cột.
- [ ] Preview.
- [ ] Export PDF.
- [ ] In thử A4 ngang.

**Đầu ra:** bản in đọc được và nội dung khớp JSON.
### Giai đoạn 9: form báo cáo
- [ ] Báo cáo danh sách phiếu.
- [ ] Báo cáo theo ngày/tháng.
- [ ] Báo cáo chỉ tiêu.
- [ ] Báo cáo mã hóa.
- [ ] Báo cáo audit.
- [ ] Export Excel/PDF nếu phù hợp.

**Đầu ra:** kiểm tra được dữ liệu sau khi nhập.
### Giai đoạn 10: đóng gói demo
- [ ] Script tạo database.
- [ ] Script seed data.
- [ ] File JSON mẫu.
- [ ] File config mẫu.
- [ ] README chạy demo.
- [ ] README ráp vào hệ thống thật.
- [ ] Checklist UAT.
- [ ] Đóng gói bản chạy thử.

* * *
## 13\. Test case nghiệm thu
### 13.1 Database
- [ ] Chạy migration trên database trắng.
- [ ] Chạy migration lần hai không lỗi.
- [ ] Thêm một cột mới bằng migration không làm mất dữ liệu.
- [ ] Xóa mềm không làm mất record vật lý.
- [ ] Index được dùng trong `EXPLAIN ANALYZE`.
- [ ] Truy vấn tháng không full scan với dataset thực tế.
### 13.2 Function
- [ ] Insert payload hợp lệ trả về `idchamsoc`.
- [ ] Update payload hợp lệ cập nhật đúng header và các cột.
- [ ] Sai `mabn` bị từ chối.
- [ ] Sai `iddienbien` bị từ chối.
- [ ] Mã chỉ tiêu không tồn tại bị từ chối.
- [ ] Mã danh mục không tồn tại bị từ chối.
- [ ] Sai min/max bị rollback.
- [ ] Trùng ngày giờ bị từ chối.
- [ ] Lock không xóa dữ liệu.
- [ ] Phiếu khóa không update được.
- [ ] Delete soft chỉ đổi `xoa=1`.
- [ ] Mọi bước đều có log.
### 13.3 Form
- [ ] Chọn bệnh nhân → thấy đúng đợt điều trị.
- [ ] Chọn đợt → thấy đúng phiếu.
- [ ] Tạo Cấp 1 → đúng các dòng Cấp 1.
- [ ] Tạo Cấp 2-3 → đúng các dòng Cấp 2-3.
- [ ] Thêm cột → header ngày giờ đúng.
- [ ] Copy cột → copy đủ `giatri` và `mahoa`.
- [ ] Sửa một ô → JSON đúng kiểu.
- [ ] Mã danh mục hiển thị đúng diễn giải.
- [ ] Nhập chữ tự do trong `DM_TEXT` không mất dữ liệu.
- [ ] Lưu → mở lại giống dữ liệu trước khi lưu.
- [ ] Phiếu khóa chỉ xem/in.
### 13.4 Report
- [ ] In được từ database.
- [ ] In được từ file JSON.
- [ ] Cấp 1 đúng layout.
- [ ] Cấp 2-3 đúng layout.
- [ ] Mã hóa in đúng diễn giải.
- [ ] 10 cột với 4 cột/trang sinh đúng 3 tờ.
- [ ] Tách ngày đúng, không trộn cột khác ngày.
- [ ] Không có `toso` trong bảng dữ liệu.
- [ ] Preview và PDF có cùng nội dung.
- [ ] Tên nhân viên lấy từ snapshot, không đổi khi danh mục nhân viên thay đổi.
### 13.5 Báo cáo
- [ ] Lọc một ngày.
- [ ] Lọc một tháng.
- [ ] Lọc bệnh nhân.
- [ ] Lọc khoa.
- [ ] Lọc loại phiếu.
- [ ] Thống kê mã hóa.
- [ ] Mở audit của một phiếu.

* * *
## 14\. Nguyên tắc mở rộng khi ráp hệ thống thật
*   Không đổi `maso` đã được dùng làm key JSONB.
*   Không đổi ý nghĩa `kieunhap` tùy tiện; nếu đổi, tạo version cấu hình mới.
*   Không xóa cứng danh mục đang được phiếu cũ sử dụng; dùng `xoa=1`.
*   Không ghi trực tiếp bảng nghiệp vụ từ WinForms.
*   Không lưu `toso`.
*   Không lưu ảnh ký số trong bảng phiếu; quy trình ký số riêng.
*   Khi hệ thống thật có thêm trường header, bổ sung vào JSON snapshot hoặc thêm cột thật nếu cần query/index.
*   Khi cần thống kê chỉ tiêu thường xuyên, thêm expression index hoặc bảng báo cáo/materialized view riêng.
*   Khi có loại phiếu mới, ưu tiên thêm dữ liệu cấu hình và report layout mới, không copy toàn bộ form.
*   Nếu cấu trúc mẫu giấy thay đổi lớn, tạo `layout` mới nhưng giữ chung model JSONB.

* * *
## 15\. Definition of Done
App chỉ được xem là hoàn thành demo khi:
- [ ] Có thể chạy từ database trắng bằng script.
- [ ] Có dữ liệu bệnh nhân, đợt điều trị, nhân viên và phiếu mẫu.
- [ ] Chọn `mabn` → `makb` → `maba` → `iddienbien` → danh sách phiếu.
- [ ] Tạo và lưu được cả Cấp 1 và Cấp 2-3.
- [ ] Dữ liệu đi qua PostgreSQL function bằng JSONB.
- [ ] Có CRUD, xóa mềm, khóa/mở khóa.
- [ ] Có log ở form, function và report.
- [ ] Form tự sinh từ danh mục.
- [ ] Report tự sinh từ JSON.
- [ ] 10 cột với cấu hình 4 cột in sinh đúng 3 tờ, không lưu số tờ.
- [ ] Có form báo cáo ngày/tháng.
- [ ] Có file JSON để test in riêng.
- [ ] Có checklist pass/fail và ảnh chụp kết quả demo.
- [ ] Có hướng dẫn ráp từng bảng/function vào hệ thống thật.

**Ưu tiên triển khai:** database + function trước, form sau, report JSON độc lập trước rồi mới nối database. Đừng làm UI trước khi payload và paging đã chạy đúng, đó là cách nhanh nhất để tránh viết lại cả app.

# TECH-01 – Form nhập liệu động, JSONB và lưu phiếu

# TECH-01 – Form nhập liệu động, JSONB và lưu phiếu
> **Tài liệu thực thi cho agent.** Đây là page con của Private ([https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178](https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178)). Không triển khai logic khác với PLAN v3 nếu chưa cập nhật plan.  
> **Tên file bàn giao:** `TECH-01_FormNhapLieu_DynamicGrid_JSON_Save.md`  
> **Mục tiêu:** tạo form WinForms DevExpress 17.1 trên .NET Framework 4.5, C# 5/6, Npgsql 2.2.3, Newtonsoft.Json 13.0.3; form sinh động theo metadata PostgreSQL, gom toàn bộ dữ liệu thành JSONB và lưu qua function duy nhất.
* * *
## 1\. Phạm vi và nguyên tắc bắt buộc
### 1.1 Phạm vi
Form phải hỗ trợ:
*   Chọn bệnh nhân và đợt điều trị.
*   Tạo phiếu Cấp 1 hoặc Cấp 2-3.
*   Sinh dòng chỉ tiêu từ `current.cs_dm_chitieu`.
*   Sinh cột thời điểm runtime.
*   Nhập số, text, memo, danh mục, danh mục + text, boolean, giá trị tính.
*   Nhập mã hóa `T`, `XN`, `CLS`, `C`, `TV`.
*   Copy cột trước.
*   Lưu insert/update bằng một payload JSONB.
*   Đọc lại payload và dựng lại grid.
*   Xóa mềm, khóa, mở khóa theo function.
*   Ghi log tại các bước chính.
### 1.2 Không được làm
*   Không viết SQL insert/update nghiệp vụ trực tiếp trong Form.
*   Không lưu từng ô ngay khi người dùng nhập.
*   Không lưu `toso`.
*   Không hard-code danh sách dòng của phiếu trong C#.
*   Không hard-code số cột in trong form.
*   Không dùng `DataSet` làm model nghiệp vụ cuối cùng.
*   Không đổi mã `maso` đã được lưu trong JSONB.

* * *
## 2\. Cấu trúc file phải tạo

```plain
CsCareDemo.Domain/
  Models/CsPhieuChamSocModel.cs
  Models/CsCotThoiDiemModel.cs
  Models/CsChiTieuConfigModel.cs
  Models/CsDanhMucValueModel.cs
  Models/CsMaHoaModel.cs
  Models/CsPayloadModel.cs
  Models/CsFunctionResultModel.cs

CsCareDemo.Data/
  Repositories/CsConfigRepository.cs
  Repositories/CsPhieuRepository.cs
  Repositories/CsPatientRepository.cs
  Repositories/CsLogRepository.cs
  Sql/CsSqlNames.cs

CsCareDemo.WinForms/
  Forms/frmPhieuChamSocEdit.cs
  Forms/frmPhieuChamSocEdit.Designer.cs
  Forms/frmPhieuChamSocList.cs
  Forms/frmPhieuJsonViewer.cs
  Controls/CsDynamicCareGrid.cs
  Controls/CsTimeColumnDialog.cs
  Controls/CsHeaderEditor.cs
  Editors/CsEditorFactory.cs
  Editors/CsFreeTextCodeEditor.cs
  Services/CsGridMapper.cs
  Services/CsPayloadBuilder.cs
  Services/CsClientLogService.cs
  Validation/CsClientValidator.cs

Tests/
  CsPayloadBuilderTests.cs
  CsGridMapperTests.cs
  CsDynamicGridTests.cs
  CsRoundTripTests.cs
```

**Quy tắc:** tên class, method, DTO và JSON key dùng đúng tài liệu này; nếu cần đổi phải đổi đồng bộ toàn solution.

* * *
## 3\. JSON contract
### 3.1 Payload gửi vào function

```json
{
  "mode": "SAVE",
  "idchamsoc": null,
  "maloai": "CS_C23",
  "mabn": "63408",
  "makb": "KB_DEMO_001",
  "maba": "010307/26",
  "iddienbien": 88123,
  "ngaychamsoc": "2026-03-31",
  "hanhchinh": {
    "tenbn": "Trịnh Ngọc Linh Đan",
    "ngaysinh": "2023-05-27",
    "gioitinh": "Nữ",
    "tenkhoa": "KHOA NỘI TỔNG HỢP",
    "phong": "Buồng 413",
    "giuong": "H029",
    "ms": "38/BV2",
    "chandoan": "[J06.9] Nhiễm trùng đường hô hấp trên cấp, không phân loại"
  },
  "thongtinchung": {
    "cannang": 15,
    "bmi": 16.62,
    "co_diung": false,
    "tiensudiung": null,
    "ghichu_dd": "Hướng dẫn tập thở + ho có kiểm soát...",
    "bangiao": null
  },
  "chandoandd": [
    {
      "stt": 1,
      "ma": "HH",
      "chandoan": "Ho không hiệu quả liên quan đến yếu cơ hô hấp",
      "muctieu": "NB ho tống đàm hiệu quả sau can thiệp",
      "ketqua": null
    }
  ],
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

### 3.2 Quy tắc JSON
*   Số phải là JSON number, không phải chuỗi.
*   Boolean phải là JSON boolean.
*   Danh mục đơn lưu mã string.
*   Danh mục nhiều lựa chọn lưu JSON array mã string.
*   `DM_TEXT` lưu `{ "ma": "...", "txt": "..." }`; chỉ có mã hoặc chỉ có text đều hợp lệ.
*   Ô rỗng không đưa vào `giatri`.
*   Mã tự do trong `mahoa` lưu `{ "txt": "..." }`.
*   Ngày dùng `yyyy-MM-dd`, giờ dùng `HH:mm`.
*   Không serialize `DBNull`.
*   Không serialize tên hiển thị thay cho mã.

* * *
## 4\. Luồng mở form

```plain
frmPhieuChamSocList
  ↓ chọn BN / đợt điều trị / phiếu
frmPhieuChamSocEdit.Load
  ↓
1. Kiểm tra connection
2. Ghi log FORM_OPEN
3. Nếu phiếu mới: lấy dữ liệu nền và tạo model rỗng
4. Nếu phiếu cũ: gọi cs_get_phieuchamsoc(idchamsoc)
5. Gọi cs_get_cauhinh(maloai)
6. Deserialize cấu hình
7. Build dictionary metadata
8. Build header
9. Build danh sách cột
10. Build grid động
11. Apply dữ liệu JSON vào grid
12. Set trạng thái readonly nếu đã khóa
```

### 4.1 Thứ tự gọi database
Không gọi database trong `CustomRowCellEdit`, `CellValueChanged` hoặc vòng lặp dựng grid. Metadata phải được nạp một lần rồi cache trong form.

```plain
var configJson = _configRepository.GetConfig(maloai);
var config = JsonConvert.DeserializeObject<CsFormConfigModel>(configJson);

var detailJson = idchamsoc.HasValue
    ? _phieuRepository.GetDetail(idchamsoc.Value)
    : null;
```

### 4.2 Cache cấu hình
Cache theo key `maloai + version cấu hình` trong thời gian sống của form. Khi danh mục thay đổi, nút `Tải lại cấu hình` phải xóa cache và rebuild grid.

* * *
## 5\. Model cấu hình cần có

```plain
public class CsChiTieuConfigModel
{
    public string maso { get; set; }
    public string manhom { get; set; }
    public string nhomcha { get; set; }
    public string tennhom { get; set; }
    public string diengiai { get; set; }
    public string kieunhap { get; set; }
    public string type_dm { get; set; }
    public bool chon_nhieu { get; set; }
    public string donvi { get; set; }
    public decimal? gt_min { get; set; }
    public decimal? gt_max { get; set; }
    public bool batbuoc { get; set; }
    public string congthuc { get; set; }
    public int thutu { get; set; }
    public Dictionary<string, string> lienthong { get; set; }
}

public class CsCotThoiDiemModel
{
    public short thutu { get; set; }
    public DateTime ngay { get; set; }
    public TimeSpan gio { get; set; }
    public string manv { get; set; }
    public string tennv_snapshot { get; set; }
    public string ma_phancap { get; set; }
    public JObject giatri { get; set; }
    public JObject mahoa { get; set; }
}
```

C# 5/6: không dùng nullable reference type, record, switch expression, interpolated features không được compiler hiện tại hỗ trợ.

* * *
## 6\. Luồng tạo Grid động
### 6.1 Chuẩn bị DataTable
Tạo `CsDynamicCareGrid.BuildDataTable(config, columns)`:

```plain
MASO       string, hidden
MANHOM     string, hidden
NHOMCHA    string, hidden
NHOMHIENTHI string, visible/group
TENDONG    string, fixed left, readonly
KIEUNHAP   string, hidden
C1         object
C2         object
...
Cn         object
```

Một row tương ứng một `cs_dm_chitieu`. Không tạo row cho chỉ tiêu `xoa=1`, không áp dụng loại phiếu, hoặc không có thứ tự trong `apdung`.
### 6.2 Tạo cột thời điểm
`CsDynamicCareGrid.AddTimeColumn(CsCotThoiDiemModel column)`:
*   Tạo DataColumn `C1`, `C2`, ... theo `thutu`.
*   Caption gồm 2 dòng: `dd/MM` và `HH:mm`.
*   Gắn metadata `Tag = CsCotThoiDiemModel` vào `GridColumn`.
*   Cho phép chỉnh ngày/giờ qua popup, không sửa trực tiếp caption.
*   Kiểm tra trùng `(ngay, gio)` trước khi thêm.
*   Cột dữ liệu vẫn tồn tại dù mọi ô đều rỗng.
### 6.3 Group nhiều cấp
DevExpress 17.1 GridView không nên phụ thuộc vào grouping phức tạp khi cần merge như bản giấy. Làm như sau:
*   `NHOMHIENTHI = nhomcha + " / " + ten nhom`.
*   Group theo `NHOMHIENTHI` để nhập liệu dễ nhìn.
*   Cột `TENDONG` fixed left.
*   Report sẽ xử lý merge nhóm riêng, không dùng layout GridView làm nguồn in.
### 6.4 Tạo editor cache
File `Editors/CsEditorFactory.cs` tạo một `RepositoryItem` cho mỗi `maso`:

| `kieunhap` | Editor |
| ---| --- |
| `SO` | `RepositoryItemSpinEdit` với min/max |
| `TEXT` | `RepositoryItemTextEdit` |
| `MEMO` | `RepositoryItemMemoExEdit` |
| `DM` đơn | `RepositoryItemLookUpEdit` |
| `DM` nhiều | `RepositoryItemCheckedComboBoxEdit` |
| `DM_TEXT` | control custom gồm Combo + TextEdit |
| `BOOL` | `RepositoryItemCheckEdit` |
| `TINH` | `RepositoryItemTextEdit`, readonly |

Không khởi tạo editor mỗi lần cell redraw.
### 6.5 `CustomRowCellEdit`

```plain
private void gridView_CustomRowCellEdit(object sender,
    DevExpress.XtraGrid.Views.Grid.CustomRowCellEditEventArgs e)
{
    if (e.Column == _colTenDong) return;
    if (e.RowHandle < 0) return;
    if (!e.Column.FieldName.StartsWith("C")) return;

    string maso = Convert.ToString(
        gridView.GetRowCellValue(e.RowHandle, _colMaso));

    RepositoryItem editor;
    if (_editorCache.TryGetValue(maso, out editor))
        e.RepositoryItem = editor;
}
```

### 6.6 Editor value normalization
Mọi editor phải trả về giá trị trung gian chuẩn, không để `LookUpEdit` trả object tùy ý:

```plain
public class CsCellValue
{
    public string maso { get; set; }
    public string text { get; set; }
    public object raw { get; set; }
    public string kind { get; set; }
}
```

Trước khi build JSON, `CsGridMapper` chuyển giá trị trung gian về kiểu đúng theo `kieunhap`.

* * *
## 7\. Toolbar cột thời điểm
### 7.1 Thêm cột
Popup `CsTimeColumnDialog` có:
*   Ngày.
*   Giờ.
*   Phân cấp chăm sóc.
*   Điều dưỡng thực hiện.

Mặc định:
*   Ngày = ngày chăm sóc.
*   Giờ = giờ hiện tại làm tròn 5 phút.
*   Điều dưỡng = tài khoản đăng nhập map sang `dmnhanvien`.

Validate:
*   Ngày bắt buộc.
*   Giờ bắt buộc.
*   Không trùng trong cùng phiếu.
*   `manv` phải tồn tại trong `current.dmnhanvien` hoặc danh sách demo.
*   Không vượt giới hạn cột nhập nếu loại phiếu có cấu hình giới hạn nhập.
### 7.2 Copy cột trước
`CsGridMapper.CopyColumn(sourceIndex, targetIndex)`:
*   Copy toàn bộ cell value.
*   Copy `mahoa`.
*   Không copy `ngay`, `gio`, `thutu`, `manv`.
*   Không copy `id` database.
*   Sau copy, cập nhật UI và ghi `COLUMN_COPY`.
### 7.3 Xóa cột
Chỉ xóa trong model trước khi lưu. Nếu phiếu đã tồn tại, function update sẽ thay thế dữ liệu chi tiết trong transaction. Không xóa vật lý dữ liệu database.

* * *
## 8\. Build JSON payload
### 8.1 Class chính
File `Services/CsPayloadBuilder.cs`:

```plain
public JObject BuildPayload()
{
    gridView.CloseEditor();
    gridView.UpdateCurrentRow();

    var payload = new JObject();
    payload["mode"] = _isNew ? "INSERT" : "UPDATE";
    payload["idchamsoc"] = _id.HasValue ? (JToken)_id.Value : JValue.CreateNull();
    payload["maloai"] = _maloai;
    payload["mabn"] = _header.Mabn;
    payload["makb"] = _header.Makb;
    payload["maba"] = _header.Maba;
    payload["iddienbien"] = _header.IdDienBien;
    payload["ngaychamsoc"] = _header.NgayChamSoc.ToString("yyyy-MM-dd");
    payload["hanhchinh"] = BuildHanhChinh();
    payload["thongtinchung"] = BuildThongTinChung();
    payload["chandoandd"] = BuildChanDoan();
    payload["cot"] = BuildColumns();
    return payload;
}
```

### 8.2 Build một cột

```plain
private JObject BuildColumn(int index)
{
    var c = _columns[index];
    var result = new JObject();
    result["thutu"] = c.thutu;
    result["ngay"] = c.ngay.ToString("yyyy-MM-dd");
    result["gio"] = c.gio.ToString(@"hh\:mm");
    result["manv"] = c.manv;
    result["ma_phancap"] = c.ma_phancap;
    result["giatri"] = BuildValues(index);
    result["mahoa"] = c.mahoa ?? new JObject();
    return result;
}
```

### 8.3 Build giá trị theo kiểu nhập
*   `SO`: parse bằng `CultureInfo.InvariantCulture`, kiểm tra min/max client.
*   `TEXT`: giữ chuỗi nguyên văn.
*   `MEMO`: giữ xuống dòng.
*   `DM`: lấy `maso`, không lấy `diengiai`.
*   `DM` nhiều: mảng mã, loại bỏ duplicate.
*   `DM_TEXT`: `{ma, txt}`.
*   `BOOL`: true/false.
*   `TINH`: tính lại từ dữ liệu, không tin giá trị người dùng nhập.

Nếu giá trị null hoặc chuỗi rỗng: bỏ key khỏi object `giatri`.
### 8.4 Build mã hóa
Năm nhóm tối thiểu:

```json
{
  "T": ["1"],
  "XN": [{"txt":"Kính mời bác sĩ mắt soi đáy mắt"}],
  "CLS": ["1", "2", {"txt":"Siêu âm tim cấp cứu tại giường"}],
  "C": ["C2", "C3"],
  "TV": ["4", "10"]
}
```

Kiểm tra mã có trong `cs_dm_mahoa` trước khi gửi. Nội dung tự do không cần mã danh mục nhưng phải có `txt` khác rỗng.

* * *
## 9\. Validate client trước khi gọi DB
`CsClientValidator.Validate(payload, config)` trả về danh sách lỗi có `path`, `maso`, `message`.

Thứ tự:

1. Header bắt buộc.
2. Phiếu có ít nhất một cột.
3. Cột có ngày/giờ hợp lệ.
4. Không trùng ngày/giờ.
5. Key chỉ tiêu hợp lệ.
6. Kiểu giá trị đúng.
7. Min/max.
8. Danh mục tồn tại.
9. Mã hóa tồn tại hoặc có text tự do.
10. Chỉ tiêu bắt buộc.

Client validate chỉ để phản hồi nhanh. PostgreSQL vẫn phải validate lại.

Thông báo lỗi phải chỉ rõ:

```plain
Cột 03 - 13:00 - Nhiệt độ: giá trị 45 vượt mức tối đa 43.
Cột 02 - 10:00 - Chế độ ăn: mã SUA không tồn tại trong danh mục CHEDOAN.
```

* * *
## 10\. Gọi PostgreSQL function
### 10.1 Repository
File `CsPhieuRepository.cs`:

```plain
public long Save(string json)
{
    using (var cn = new NpgsqlConnection(_connectionString))
    using (var cmd = new NpgsqlCommand(
        "select current.cs_luu_phieuchamsoc(@payload::jsonb, @mode, @manv)", cn))
    {
        cmd.Parameters.AddWithValue("payload", json);
        cmd.Parameters.AddWithValue("mode", _mode);
        cmd.Parameters.AddWithValue("manv", _currentUser);
        cn.Open();
        return Convert.ToInt64(cmd.ExecuteScalar());
    }
}
```

Agent phải kiểm tra API thực tế của Npgsql 2.2.3 trong solution; không tự dùng API chỉ có ở Npgsql mới.
### 10.2 Transaction
Transaction nghiệp vụ nằm trong PostgreSQL function. C# không mở transaction nhiều bước cho cùng một phiếu. Function chịu trách nhiệm:
*   kiểm tra mode;
*   `FOR UPDATE` header;
*   validate;
*   upsert header;
*   thay thế/ghi chi tiết;
*   ghi log;
*   raise exception để rollback.
### 10.3 Sau khi lưu thành công
1. Ghi `SAVE_SUCCESS` ở client.
2. Nhận `idchamsoc`.
3. Gọi `cs_get_phieuchamsoc(id)`.
4. Deserialize lại.
5. Rebuild grid từ dữ liệu DB.
6. So sánh payload trước/sau với rule bỏ qua field server như timestamp.
7. Hiện ID phiếu và trạng thái.
### 10.4 Khi lỗi
*   Ghi `SAVE_ERROR` với mã lỗi, không ghi mật khẩu.
*   Hiện lỗi PostgreSQL đã chuẩn hóa tiếng Việt.
*   Không đóng form.
*   Giữ nguyên dữ liệu trên màn hình để sửa.
*   Không retry tự động khi lỗi validation.
*   Chỉ cho retry khi lỗi connection tạm thời và người dùng bấm retry.

* * *
## 11\. CRUD và trạng thái

| Thao tác | Mode function | Điều kiện |
| ---| ---| --- |
| Tạo | `INSERT` | phiếu chưa có |
| Lưu | `SAVE` | tự nhận insert/update |
| Sửa | `UPDATE` | `trangthai <> 3`, `xoa=0` |
| Xóa | `DELETE_SOFT` | yêu cầu lý do |
| Khóa | `LOCK` | người dùng thực hiện |
| Mở khóa | `UNLOCK` | quyền phù hợp, ghi lý do |
| Cập nhật header | `UPDATE_HEADER` | không thay cột thời điểm |

Trạng thái:

```plain
0 = nháp
1 = đã lưu
2 = đã ký nghiệp vụ nếu có
3 = đã khóa
```

Form chỉ cho edit khi `xoa=0` và `trangthai != 3`.

* * *
## 12\. Log bắt buộc
Client log tối thiểu:

| Event | Khi nào |
| ---| --- |
| `FORM_OPEN` | mở form |
| `CONFIG_LOAD` | tải metadata |
| `NEW_CLICK` | tạo mới |
| `COLUMN_ADD` | thêm cột |
| `COLUMN_COPY` | copy cột |
| `COLUMN_DELETE` | xóa cột trong bộ nhớ |
| `SAVE_CLICK` | bấm lưu |
| `SAVE_SUCCESS` | function thành công |
| `SAVE_ERROR` | function lỗi |
| `LOCK_CLICK` | khóa |
| `UNLOCK_CLICK` | mở khóa |
| `DELETE_SOFT` | xóa mềm |
| `JSON_EXPORT` | xuất JSON |

Payload log lớn phải có cấu hình `LogFullPayload=true/false`; mặc định demo là true, production có thể lưu hash + metadata.

* * *
## 13\. Test case kỹ thuật
### 13.1 Grid
- [ ] CS\_C23 có đúng các dòng theo `apdung`.
- [ ] CS\_C1 có đúng các dòng khác CS\_C23.
- [ ] Nhóm cha/con hiển thị đúng.
- [ ] Cột rỗng vẫn tồn tại.
- [ ] Copy cột không copy ngày/giờ/nhân viên.
- [ ] Editor đúng kiểu theo `kieunhap`.
- [ ] RepositoryItem không bị tạo lặp khi scroll.
### 13.2 JSON
- [ ] Số là number.
- [ ] Danh mục là mã.
- [ ] Danh mục nhiều là array.
- [ ] DM\_TEXT giữ cả mã và text.
- [ ] Ô rỗng không sinh key.
- [ ] Mã tự do nằm trong `mahoa`.
- [ ] JSON parse lại không mất dữ liệu Unicode tiếng Việt.
### 13.3 Lưu
- [ ] Insert payload Linh Đan tạo được phiếu.
- [ ] Update chỉ đổi một ô nhưng không mất các ô khác.
- [ ] Header-only update không mất cột.
- [ ] Phiếu khóa bị từ chối sửa.
- [ ] Trùng ngày/giờ bị rollback.
- [ ] Mã lạ bị rollback.
- [ ] Sai min/max bị rollback.
- [ ] Log có `SAVE_SUCCESS` hoặc `SAVE_ERROR`.
### 13.4 Definition of Done
- [ ] Form chạy trên database demo từ script trắng.
- [ ] Nhập lại được phiếu Cấp 2-3 Linh Đan.
- [ ] Nhập được phiếu Cấp 1 Dương Trọng Phú.
- [ ] Đóng/mở lại form dữ liệu không đổi.
- [ ] Có file JSON payload mẫu trong `DemoData/JsonPayload/`.
- [ ] Agent có thể chạy test mà không cần database production.

# TECH-02 – Form chọn in, Report động và tự tách tờ

# TECH-02 – Form chọn in, Report động và tự tách tờ
> **Tài liệu thực thi cho agent.** Đây là page con của Private ([https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178](https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178)). Phải đọc PLAN v3 và TECH-01 trước khi code.  
> **Tên file bàn giao:** `TECH-02_FormIn_ReportDong_Paging.md`  
> **Mục tiêu:** lấy JSON phiếu từ PostgreSQL hoặc file JSON độc lập, dựng report DevExpress runtime bám sát mẫu giấy Cấp 1/Cấp 2-3, tự chia tờ theo ngày và cấu hình số cột in, không lưu số tờ.
* * *
## 1\. Phạm vi
Form in phải hỗ trợ:
*   Chọn bệnh nhân, đợt điều trị, diễn biến.
*   Lọc phiếu theo ngày/khoảng ngày/loại phiếu.
*   Chọn một hoặc nhiều phiếu.
*   Xem danh sách cột thời điểm trước khi in.
*   Tự sắp xếp cột ngày + giờ.
*   Tự tách page theo ngày và `socot_in`.
*   Preview report.
*   In máy in.
*   Export PDF.
*   Nạp file JSON và in không cần truy cập DB.
*   Ghi log chọn in, preview, in, xuất PDF, lỗi report.

Không lưu `toso`, không thêm số tờ vào `cs_phieuchamsoc` hoặc `cs_phieuchamsoc_ct`.

* * *
## 2\. Cấu trúc file phải tạo

```plain
CsCareDemo.Reports/
  Models/ReportPhieuModel.cs
  Models/ReportColumnModel.cs
  Models/ReportPageModel.cs
  Services/ReportJsonLoader.cs
  Services/ReportDataService.cs
  Services/ReportPagingService.cs
  Services/ReportValueRenderer.cs
  Services/ReportCodeRenderer.cs
  Services/ReportSnapshotBuilder.cs
  Builders/ReportHeaderBuilder.cs
  Builders/ReportC1TableBuilder.cs
  Builders/ReportC23TableBuilder.cs
  Builders/ReportFooterBuilder.cs
  Builders/ReportCellFactory.cs
  Reports/rptPhieuChamSocBase.cs
  Reports/rptPhieuChamSocC1.cs
  Reports/rptPhieuChamSocC23.cs
  Reports/rptPhieuChamSocDocument.cs

CsCareDemo.WinForms/
  Forms/frmPhieuPrintSelect.cs
  Forms/frmReportPreview.cs
  Forms/frmPhieuJsonViewer.cs
  Controls/CsPrintColumnSelector.cs

Tests/
  ReportPagingServiceTests.cs
  ReportJsonLoaderTests.cs
  ReportValueRendererTests.cs
  ReportC1BuilderTests.cs
  ReportC23BuilderTests.cs
  ReportPdfSmokeTests.cs

DemoData/ReportJson/
  c23_010307_26_20260331.json
  c1_022580_26_20260722.json
  c23_10columns.json
```

* * *
## 3\. Nguồn dữ liệu report
### 3.1 Nguồn database
Form gọi:

```plain
cs_get_phieuchamsoc(idchamsoc)
        ↓
JSON full phiếu + cột + cấu hình + mã hóa hiển thị
        ↓
ReportSnapshotBuilder
        ↓
ReportPagingService
        ↓
XtraReport runtime
```

### 3.2 Nguồn file JSON
File JSON phải có cùng contract với function, tối thiểu:

```json
{
  "phieu": {
    "idchamsoc": 1001,
    "maloai": "CS_C23",
    "mabn": "63408",
    "maba": "010307/26",
    "iddienbien": 88123,
    "ngaychamsoc": "2026-03-31",
    "hanhchinh": {},
    "thongtinchung": {},
    "chandoandd": []
  },
  "cauhinh": {
    "ms": "38/BV2",
    "socot_in": 4,
    "layout": "C23"
  },
  "chitieu": [],
  "cot": [],
  "mahoa_hienthi": []
}
```

`ReportJsonLoader` phải validate JSON trước khi dựng report và báo path lỗi cụ thể.

* * *
## 4\. Data model report

```plain
public class ReportPhieuModel
{
    public long IdChamSoc { get; set; }
    public string Maloai { get; set; }
    public string MsBieuMau { get; set; }
    public string Mabn { get; set; }
    public string Makb { get; set; }
    public string Maba { get; set; }
    public long? IdDienBien { get; set; }
    public DateTime NgayChamSoc { get; set; }
    public JObject HanhChinh { get; set; }
    public JObject ThongTinChung { get; set; }
    public JArray ChanDoanDd { get; set; }
    public List<ReportColumnModel> Cot { get; set; }
    public List<ReportIndicatorModel> ChiTieu { get; set; }
}

public class ReportColumnModel
{
    public int ThuTu { get; set; }
    public DateTime Ngay { get; set; }
    public TimeSpan Gio { get; set; }
    public string Manv { get; set; }
    public string TenNv { get; set; }
    public string MaPhanCap { get; set; }
    public JObject GiaTri { get; set; }
    public JObject MaHoa { get; set; }
}

public class ReportPageModel
{
    public int RuntimePageNumber { get; set; }
    public DateTime Ngay { get; set; }
    public List<ReportColumnModel> Cot { get; set; }
    public ReportPhieuModel Phieu { get; set; }
}
```

`RuntimePageNumber` chỉ tồn tại trong report runtime, không serialize ngược database.

* * *
## 5\. Form `frmPhieuPrintSelect`
### 5.1 Bố cục

```plain
┌ Bộ lọc ─────────────────────────────────────────────────────┐
│ Bệnh nhân | Mã BA | Diễn biến | Từ ngày | Đến ngày | Loại │
├ Danh sách phiếu ────────────────────────────────────────────┤
│ Chọn | Ngày | BN | MABA | Loại | Số cột | Trạng thái       │
├ Cột thời điểm của phiếu đang chọn ─────────────────────────┤
│ Chọn | Ngày | Giờ | Điều dưỡng | Có dữ liệu | Mã hóa       │
├ Thao tác ───────────────────────────────────────────────────┤
│ Preview | In | Xuất PDF | Nạp JSON | Đóng                  │
└──────────────────────────────────────────────────────────────┘
```

### 5.2 Luồng xử lý

```plain
1. Người dùng chọn BN / đợt / diễn biến
2. Gọi cs_ds_phieuchamsoc với bộ lọc
3. Hiện Grid danh sách
4. Người dùng chọn phiếu
5. Gọi cs_get_phieuchamsoc từng phiếu hoặc batch nếu function hỗ trợ
6. Hiện các cột thời điểm
7. Người dùng bỏ/chọn cột nếu cần in một phần
8. Nạp cấu hình loại phiếu
9. Validate dữ liệu report
10. Gọi ReportPagingService
11. Dựng report runtime
12. Preview / Print / PDF
13. Ghi log kết quả
```

Không cho chọn cột thuộc ngày khác để trộn vào cùng một page. Nếu người dùng chọn nhiều ngày, service tạo nhóm page riêng theo ngày.
### 5.3 Nạp JSON độc lập
Nút `Nạp JSON` mở file dialog tại `DemoData/ReportJson`. Sau khi nạp:
*   Hiện mã BN, MABA, loại phiếu, số cột.
*   Cho phép xem JSON raw.
*   Cho phép chọn report layout.
*   Không gọi DB.
*   Ghi log `JSON_REPORT_LOAD`.

* * *
## 6\. Thuật toán tự tách tờ
### 6.1 Yêu cầu nghiệp vụ
*   Tờ số không lưu.
*   Số cột in lấy từ cấu hình loại phiếu trong `current.cs_dm_giatri`, type `LOAIPHIEU`.
*   Ví dụ `socot_in=4`, có 10 cột cùng ngày → 3 tờ.
*   Tách ngày trước, chia nhóm cột sau.
*   Sort theo `ngay`, `gio`, `thutu`.
*   Không trộn cột các ngày khác nhau.
*   Mỗi page có cùng header bệnh nhân nhưng chỉ chứa subset cột của page.
### 6.2 Pseudocode

```plain
public IList<ReportPageModel> SplitToRuntimePages(
    ReportPhieuModel phieu,
    IList<ReportColumnModel> selectedColumns,
    int socotIn)
{
    if (socotIn <= 0) throw new ArgumentOutOfRangeException("socotIn");

    var result = new List<ReportPageModel>();
    var sorted = selectedColumns
        .OrderBy(x => x.Ngay.Date)
        .ThenBy(x => x.Gio)
        .ThenBy(x => x.ThuTu)
        .ToList();

    var groups = sorted.GroupBy(x => x.Ngay.Date);
    int pageNo = 1;

    foreach (var day in groups)
    {
        var dayColumns = day.ToList();
        for (int i = 0; i < dayColumns.Count; i += socotIn)
        {
            result.Add(new ReportPageModel {
                RuntimePageNumber = pageNo++,
                Ngay = day.Key,
                Cot = dayColumns.Skip(i).Take(socotIn).ToList(),
                Phieu = phieu
            });
        }
    }
    return result;
}
```

### 6.3 Ví dụ kiểm thử
Input:

```plain
2026-03-31: 07:00, 08:00, 09:00, 10:00,
            11:00, 12:00, 13:00, 14:00,
            15:00, 16:00
socot_in = 4
```

Expected:

```plain
Page runtime 1: 07,08,09,10
Page runtime 2: 11,12,13,14
Page runtime 3: 15,16
```

Input 2:

```plain
2026-03-31: 07:00, 10:00, 13:00, 19:00
2026-04-01: 07:00, 10:00, 13:00, 19:00
socot_in = 4
```

Expected 2 page groups, mỗi ngày 1 page; không gộp thành 2 page theo toàn bộ danh sách.
### 6.4 Cảnh báo
*   Nếu cột không có giá trị vẫn tính là một cột vì nó tồn tại trong dữ liệu thời điểm.
*   Nếu user bỏ chọn cột, chỉ report subset được chọn; database không đổi.
*   Nếu thiếu `socot_in`, dừng report và báo cấu hình loại phiếu chưa đầy đủ.

* * *
## 7\. Dựng report runtime
### 7.1 Kiến trúc class
`rptPhieuChamSocBase` chịu trách nhiệm:
*   A4 landscape.
*   Margin.
*   Font mặc định.
*   Header/footer chung.
*   Page number runtime.
*   Export PDF.

`rptPhieuChamSocC1`:
*   Header Cấp 1.
*   Ma trận chỉ tiêu theo mẫu Cấp 1.
*   Khối can thiệp ở cuối.
*   Chữ ký điều dưỡng theo cột.

`rptPhieuChamSocC23`:
*   Header Cấp 2-3.
*   Ma trận tối đa theo page.
*   Cột phải chứa chẩn đoán ĐD/mục tiêu, ghi chú, nội dung mã hóa.
*   Chữ ký điều dưỡng theo cột.
### 7.2 Page setup

```plain
report.Landscape = true;
report.PaperKind = System.Drawing.Printing.PaperKind.A4;
report.Margins = new Margins(15, 15, 10, 10);
```

Dùng `Dpi` và `PageWidth` thực tế của DevExpress để tính width, không hard-code tổng width vượt vùng in.
### 7.3 Header
Header đọc từ snapshot `phieu.hanhchinh`, không join database trong report:
*   Sở Y tế.
*   Bệnh viện.
*   Khoa.
*   Tiêu đề phiếu.
*   MS biểu mẫu.
*   MABA.
*   IDBN.
*   Họ tên.
*   Ngày sinh và tuổi.
*   Giới tính.
*   Phòng/giường.
*   Chẩn đoán.
*   Tiền sử dị ứng.
*   Ngày chăm sóc.
*   `Tờ số: runtimePageNumber` chỉ hiển thị trên bản in.

Nếu dữ liệu snapshot thiếu field, in rỗng và ghi warning log, không crash report.
### 7.4 Tạo bảng Cấp 2-3
Cột logic:

```plain
0 = nhóm cha
1 = nhóm con
2 = tên chỉ tiêu
3..n = các cột thời điểm
last = panel chẩn đoán/mục tiêu/mã hóa
```

Header thời điểm:

```plain
Ngày | 31/03 | 31/03 | 31/03 | 31/03
Giờ  | 07:00 | 10:00 | 13:00 | 19:00
```

Mỗi row:

1. Render nhóm cha.
2. Render nhóm con.
3. Render diễn giải + đơn vị.
4. Lấy `GiaTri[maso]` của từng cột.
5. Render mã danh mục thành diễn giải.
6. Wrap text.

Cột phải:
*   Chẩn đoán điều dưỡng.
*   Mục tiêu.
*   Ghi chú điều dưỡng.
*   Nội dung mã hóa đã gom theo page.
### 7.5 Tạo bảng Cấp 1
Cột logic tương tự nhưng layout bám phiếu Cấp 1:
*   Sinh hiệu.
*   Toàn thân.
*   Hô hấp.
*   Tuần hoàn.
*   Dinh dưỡng.
*   Dịch vào/ra.
*   Theo dõi khác.
*   Can thiệp.
*   Ký và ghi tên.

Các dòng có trong metadata nhưng không có giá trị vẫn phải in để giữ khung giấy.

* * *
## 8\. Render giá trị
File `ReportValueRenderer.cs`:

```plain
public string Render(JObject giatri, ReportIndicatorModel cfg,
                     IDictionary<string, IList<ReportOptionModel>> options)
{
    if (giatri == null || giatri[cfg.Maso] == null)
        return string.Empty;

    var token = giatri[cfg.Maso];
    switch (cfg.Kieunhap)
    {
        case "SO":
        case "TINH":
            return token.ToString(Newtonsoft.Json.Formatting.None);
        case "TEXT":
        case "MEMO":
            return token.ToString();
        case "DM":
            return RenderCodeOrArray(token, cfg.TypeDm, options);
        case "DM_TEXT":
            return RenderDmText(token, cfg.TypeDm, options);
        case "BOOL":
            return token.Type == JTokenType.Boolean && token.Value<bool>()
                ? "X" : string.Empty;
        default:
            return token.ToString();
    }
}
```

### 8.1 Quy tắc danh mục
*   Mã `HONG` in `Hồng`.
*   Mảng `["CHAO","SUA"]` in `Cháo, sữa`.
*   `{ "ma":"BT", "txt":null }` in diễn giải mã `BT`.
*   `{ "ma":null, "txt":"Canula 1 l/p" }` in text tự do.
*   Mã không tìm thấy: in `[MÃ LỖI: XXX]`, ghi warning log, không im lặng bỏ mất dữ liệu.
### 8.2 Render mã hóa
Input:

```json
{
  "T": ["1"],
  "C": ["C2", "C3"],
  "TV": ["4", {"txt":"hướng dẫn người nhà lau mát cho bé"}]
}
```

Output:

```plain
- Thực hiện thuốc theo chỉ định: [1] Thực hiện y lệnh thuốc uống.
- Chăm sóc điều dưỡng: [C2] Đo dấu hiệu sinh tồn, [C3] Báo BS khám.
- Tư vấn, giáo dục sức khỏe: [4] ... , hướng dẫn người nhà lau mát cho bé.
```

Chỉ lấy mã xuất hiện trong các cột thuộc page hiện tại, tránh lặp mã từ page khác.

* * *
## 9\. Chữ ký và nhân viên
*   Chỉ in `manv` và `tennv_snapshot` đã lưu.
*   Không load ảnh chữ ký trong scope này.
*   Không thêm blob ảnh vào bảng chăm sóc.
*   Khi quy trình ký số được triển khai, nhận chữ ký từ module riêng theo `idchamsoc` và page runtime.
*   Nếu tên snapshot rỗng, fallback tra `dmnhanvien`; nếu vẫn rỗng, in mã nhân viên.

* * *
## 10\. Preview, print và PDF
### 10.1 Preview

```plain
var report = _reportFactory.Build(pageModel);
var tool = new ReportPrintTool(report);
tool.ShowPreviewDialog();
```

Tên method cụ thể phải khớp DevExpress 17.1 đang cài trong solution.
### 10.2 In
*   Cho người dùng chọn printer nếu DevExpress hỗ trợ.
*   In tất cả runtime pages theo đúng thứ tự.
*   Không in các page rỗng.
*   Trước khi in, ghi `PRINT_CLICK`.
*   Sau khi thành công ghi `PRINT_SUCCESS`; lỗi ghi `PRINT_ERROR`.
### 10.3 PDF
Tên file:

```plain
PCS_{maba}_{maloai}_{yyyyMMdd}_{timestamp}.pdf
```

Không đưa số tờ vào tên file vì một file có thể có nhiều runtime page.

Trước export:
*   Tạo thư mục nếu chưa có.
*   Kiểm tra file đang bị khóa.
*   Hỏi overwrite nếu tồn tại.
*   Ghi log đường dẫn, không log dữ liệu nhạy cảm đầy đủ.

* * *
## 11\. Test report từ JSON độc lập
### 11.1 File Cấp 2-3
`DemoData/ReportJson/c23_010307_26_20260331.json` phải chứa:
*   BN `63408`.
*   MABA `010307/26`.
*   Chẩn đoán J06.9.
*   4 cột 07:00, 10:00, 13:00, 19:00.
*   Mã hóa T/C/TV.
*   Chẩn đoán ĐD HH.
### 11.2 File Cấp 1
`DemoData/ReportJson/c1_022580_26_20260722.json` phải chứa:
*   BN `163907`.
*   MABA `022580/26`.
*   Chẩn đoán M30.3.
*   9 cột từ 09:00 đến 23:00.
*   Sinh hiệu, oxy, dịch vào/ra, theo dõi đau, BRADEN, MORSE.
*   Mã hóa T/XN/CLS/TV.
### 11.3 File paging
`DemoData/ReportJson/c23_10columns.json` phải chứa 10 cột cùng ngày, cấu hình `socot_in=4`.

Expected:
*   3 runtime pages.
*   Page 1 có 4 cột.
*   Page 2 có 4 cột.
*   Page 3 có 2 cột.
*   Database không phát sinh cột `toso`.

* * *
## 12\. Test case bắt buộc
### 12.1 Data loading
- [ ] Load JSON hợp lệ.
- [ ] JSON thiếu `phieu` báo lỗi rõ.
- [ ] JSON thiếu `cauhinh.socot_in` báo lỗi rõ.
- [ ] JSON Unicode không lỗi.
- [ ] Load từ DB và file cho cùng kết quả model.
### 12.2 Paging
- [ ] 4 cột, cấu hình 4 → 1 page.
- [ ] 10 cột, cấu hình 4 → 3 page.
- [ ] 0 cột → báo không có dữ liệu để in.
- [ ] Cột rỗng vẫn được tính.
- [ ] Hai ngày không trộn page.
- [ ] Cột không đúng thứ tự được sort lại.
- [ ] Chọn subset cột chỉ ảnh hưởng report.
### 12.3 Rendering
- [ ] Số hiển thị đúng.
- [ ] Danh mục hiển thị diễn giải.
- [ ] Danh mục nhiều lựa chọn hiển thị nối bằng dấu phẩy.
- [ ] DM\_TEXT hiển thị mã hoặc text.
- [ ] Memo wrap không làm mất chữ.
- [ ] Mã hóa hiển thị đúng nhóm và thứ tự.
- [ ] Nhân viên hiển thị đúng snapshot.
- [ ] Cấp 1 dựng đủ các nhóm.
- [ ] Cấp 2-3 có panel phải.
### 12.4 Output
- [ ] Preview không crash.
- [ ] Export PDF mở được.
- [ ] Số page PDF đúng số runtime page.
- [ ] 10 cột / 4 cột in cho đúng 3 tờ.
- [ ] Không lưu `toso`.
- [ ] File JSON có thể in lại khi database tắt.
- [ ] Log có preview/print/export success hoặc error.

* * *
## 13\. Definition of Done
- [ ] Form chọn in chạy được trên dữ liệu demo.
- [ ] In được phiếu Cấp 1 từ file JSON.
- [ ] In được phiếu Cấp 2-3 từ database.
- [ ] In được 10 cột thành 3 runtime pages với cấu hình 4 cột.
- [ ] Layout không phụ thuộc số cột cố định.
- [ ] Không có SQL lấy giá trị từng ô trong vòng lặp render.
- [ ] Không lưu số tờ vào database.
- [ ] Có file JSON test độc lập.
- [ ] Có test paging, renderer và PDF smoke test.
- [ ] Agent có thể triển khai từ các file trong cùng thư mục với PLAN v3.

# AGENT-PROMPT – Quy trình triển khai, tự kiểm thử và chứng minh kết quả

# AGENT-PROMPT – Quy trình triển khai, tự kiểm thử và chứng minh kết quả
> **Tài liệu điều khiển agent.** Agent phải đọc theo thứ tự: Private ([https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178](https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-178)) → Private ([https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-198](https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-198)) → Private ([https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-218](https://app.clickup.com/90182915138/docs/2kzn4522-458/2kzn4522-218)) → page này.  
> **Tên file xuất cùng thư mục:** `AGENT-PROMPT_Deploy_Develop_Test_Proof.md`  
> **Mục tiêu:** dùng prompt này để một agent khác triển khai app demo phiếu chăm sóc độc lập, có dữ liệu chạy được, tự kiểm thử và tạo bằng chứng chức năng bằng report/log/documentation trước khi ráp vào hệ thống thật.
* * *
## 1\. Vai trò của agent
Bạn là **Senior .NET WinForms + PostgreSQL Engineer**, chịu trách nhiệm từ database đến UI, report và tài liệu bàn giao.

Bạn phải làm việc như một engineer triển khai thật, không chỉ viết code mẫu:
*   Đọc và tuân thủ PLAN v3, TECH-01, TECH-02.
*   Tạo solution chạy được.
*   Tạo database migration chạy lặp lại an toàn.
*   Tạo dữ liệu demo gần dữ liệu phiếu thực tế.
*   Viết PostgreSQL functions có transaction, validation, log.
*   Viết form động bằng metadata.
*   Viết report động từ JSON.
*   Chạy test tự động và test thủ công.
*   Tạo bằng chứng kết quả, không được tuyên bố “đã xong” nếu chưa có output kiểm tra.

* * *
## 2\. Bối cảnh kỹ thuật không được tự ý đổi
*   .NET Framework 4.5.
*   C# 5/6.
*   PostgreSQL 11.
*   Npgsql **2.2.3**.
*   DevExpress **17.1**.
*   Newtonsoft.Json **13.0.3**.
*   PostgreSQL schema: `current`.
*   Bảng mới liên quan chăm sóc bắt đầu bằng `cs_`.
*   Dữ liệu giá trị thời điểm lưu trong JSONB.
*   Mọi thao tác ghi nghiệp vụ đi qua PostgreSQL function.
*   Không lưu `toso`; report tự sinh số tờ runtime.
*   `xoa`: 0 sử dụng, 1 xóa mềm.
*   `thangkt`, `namkt`: có trên bảng nghiệp vụ và chi tiết để truy vấn theo tháng.
*   Không lưu ảnh chữ ký trong scope này; chỉ lưu `manv` và tên snapshot.

Nếu thấy requirement mâu thuẫn với tài liệu, **dừng phần bị ảnh hưởng, ghi vào** **`docs/DECISIONS.md`****, nêu phương án và chờ quyết định**. Không âm thầm đổi kiến trúc.

* * *
## 3\. Nhiệm vụ tổng thể
Triển khai theo thứ tự:

```plain
1. Đọc tài liệu và tạo decision log
2. Tạo solution/project
3. Tạo database schema + migration
4. Seed dữ liệu demo
5. Viết và test PostgreSQL functions
6. Viết domain models + repository
7. Viết form chọn BN/đợt/phiếu
8. Viết form nhập grid động
9. Viết JSON viewer
10. Viết report từ JSON độc lập
11. Nối report với database
12. Viết form chọn in
13. Viết form báo cáo
14. Chạy regression toàn bộ
15. Đóng gói source, script, docs, evidence
```

Không làm UI đẹp trước khi database function và JSON contract chạy đúng. Không làm report database trước khi report file JSON chạy đúng.

* * *
## 4\. Cấu trúc thư mục bàn giao bắt buộc

```plain
CsCareDemo/
├── CsCareDemo.sln
├── src/
│   ├── CsCareDemo.Domain/
│   ├── CsCareDemo.Data/
│   ├── CsCareDemo.WinForms/
│   └── CsCareDemo.Reports/
├── tests/
│   ├── CsCareDemo.Tests/
│   └── sql/
├── database/
│   ├── 000_create_schema_version.sql
│   ├── 001_cs_base.sql
│   ├── 002_cs_columns.sql
│   ├── 003_cs_constraints.sql
│   ├── 004_cs_indexes.sql
│   ├── 005_cs_functions.sql
│   ├── 006_cs_seed_master.sql
│   ├── 007_cs_seed_demo.sql
│   ├── 008_cs_test_cases.sql
│   └── run_all.sql
├── DemoData/
│   ├── JsonPayload/
│   ├── ReportJson/
│   ├── Expected/
│   └── Screenshots/
├── docs/
│   ├── README.md
│   ├── INSTALL.md
│   ├── DEVELOP.md
│   ├── DATABASE.md
│   ├── FUNCTIONS.md
│   ├── FORMS.md
│   ├── REPORTS.md
│   ├── TESTING.md
│   ├── TROUBLESHOOTING.md
│   ├── DECISIONS.md
│   └── CHANGELOG.md
├── evidence/
│   ├── 01_database_migration.txt
│   ├── 02_function_tests.txt
│   ├── 03_json_roundtrip.json
│   ├── 04_report_paging.txt
│   ├── 05_report_c1.pdf
│   ├── 06_report_c23.pdf
│   ├── 07_report_10columns.pdf
│   ├── 08_audit_log.json
│   ├── 09_test_summary.md
│   └── 10_screenshots/
└── output/
    ├── build/
    └── publish/
```

Tên file không có dấu tiếng Việt để agent và script CI xử lý ổn định.

* * *
## 5\. Quy tắc triển khai database
### 5.1 Migration
Mỗi script phải:
*   Chạy được trên PostgreSQL 11.
*   Chạy lần đầu thành công.
*   Chạy lần hai không lỗi và không nhân bản dữ liệu.
*   Dùng `CREATE TABLE IF NOT EXISTS`.
*   Thêm cột bằng `ALTER TABLE ... ADD COLUMN IF NOT EXISTS`.
*   Tạo index có kiểm tra tồn tại hoặc block `DO $$ ... $$`.
*   Không xóa dữ liệu production.
*   Không đổi kiểu cột tự động.
*   Có comment bảng/cột bằng `COMMENT ON`.
*   Dùng transaction khi phù hợp.
*   Ghi version vào `current.cs_schema_version`.
### 5.2 Bảng bắt buộc
*   `current.cs_dm_nhom`.
*   `current.cs_dm_chitieu`.
*   `current.cs_dm_giatri`.
*   `current.cs_dm_mahoa`.
*   `current.cs_phieuchamsoc`.
*   `current.cs_phieuchamsoc_ct`.
*   `current.cs_log_xuly`.
*   `current.cs_schema_version`.

Nếu database demo thiếu bảng nền, tạo bảng tối thiểu:
*   `current.dmbenhnhan`.
*   `current.qtdieutri`.
*   `current.dmnhanvien`.

Phải ghi rõ trong docs rằng đây là bảng mô phỏng và khi ráp hệ thống thật phải map sang bảng hiện hữu.
### 5.3 Kiểm thử migration
Agent phải chạy và lưu output:

```plain
psql -f database/run_all.sql
psql -f database/run_all.sql
psql -f database/008_cs_test_cases.sql
```

Bằng chứng phải chứng minh:
*   Lần 1 tạo đủ bảng.
*   Lần 2 không lỗi.
*   Đủ cột.
*   Đủ index.
*   Đủ comment quan trọng.
*   Seed không bị duplicate.
*   `evidence/01_database_migration.txt` có timestamp, phiên bản PostgreSQL, kết quả từng script.

* * *
## 6\. Quy tắc PostgreSQL functions
### 6.1 Function bắt buộc
*   `current.cs_get_cauhinh(maloai)`.
*   `current.cs_luu_phieuchamsoc(payload jsonb, mode varchar, manv varchar)`.
*   `current.cs_ds_phieuchamsoc(...)`.
*   `current.cs_get_phieuchamsoc(idchamsoc)`.
*   `current.cs_lock_phieu(idchamsoc, manv)`.
*   `current.cs_unlock_phieu(idchamsoc, manv)`.
*   `current.cs_delete_soft_phieu(idchamsoc, manv, lydo)`.
*   Các function báo cáo theo PLAN v3.
### 6.2 Thứ tự xử lý function lưu
1. Kiểm tra mode.
2. Kiểm tra mã BN/đợt/diễn biến/loại phiếu.
3. Lấy cấu hình.
4. Khóa header bằng `FOR UPDATE` nếu update.
5. Kiểm tra `xoa` và trạng thái.
6. Validate ngày/giờ không trùng.
7. Validate key JSONB.
8. Validate kiểu, min/max, danh mục, mã hóa.
9. Lưu header.
10. Lưu/thay thế chi tiết trong transaction.
11. Set `thangkt`, `namkt`.
12. Ghi log.
13. Trả `idchamsoc` hoặc lỗi có mã nghiệp vụ.
### 6.3 Bằng chứng function
Mỗi test case phải có:
*   Payload đầu vào.
*   Lệnh gọi.
*   Kết quả mong đợi.
*   Kết quả thực tế.
*   Query kiểm tra sau gọi.
*   Kết luận PASS/FAIL.

Bắt buộc test:
*   Insert hợp lệ.
*   Update hợp lệ không mất các key khác.
*   Header-only update không mất cột.
*   Mã chỉ tiêu lạ.
*   Sai kiểu JSON.
*   Sai min/max.
*   Mã danh mục lạ.
*   Mã hóa lạ.
*   Trùng ngày/giờ.
*   Phiếu khóa.
*   Xóa mềm.
*   Mở khóa.
*   Rollback khi lỗi giữa transaction.
*   Lọc theo `mabn`, `makb`, `maba`, `iddienbien`, tháng/năm.

Lưu bằng chứng vào `evidence/02_function_tests.txt` và JSON round-trip vào `evidence/03_json_roundtrip.json`.

* * *
## 7\. Quy tắc phát triển Form
### 7.1 Form nhập
Form phải sinh từ:
*   `cs_get_cauhinh`.
*   Danh sách cột thời điểm.
*   JSON chi tiết phiếu nếu mở phiếu cũ.

Không hard-code dòng phiếu. Không gọi database trong event render cell.
### 7.2 Luồng lưu

```plain
CloseEditor
→ UpdateCurrentRow
→ ClientValidate
→ Build JObject payload
→ Serialize Unicode JSON
→ Call cs_luu_phieuchamsoc
→ Reload cs_get_phieuchamsoc
→ Rebuild grid
→ Compare round-trip
→ Log success
```

Nếu lỗi validation:
*   Không gọi function.
*   Giữ nguyên màn hình.
*   Hiển thị path lỗi.
*   Ghi client log.

Nếu lỗi database:
*   Không đóng form.
*   Hiển thị lỗi nghiệp vụ.
*   Ghi log lỗi.
*   Không retry validation.
### 7.3 Chứng minh form
Agent phải tạo:
*   Screenshot form Cấp 2-3 có 4 cột.
*   Screenshot form Cấp 1 có 9 cột.
*   Screenshot editor số/danh mục/memo/mã hóa.
*   File payload trước lưu.
*   File JSON sau đọc lại.
*   So sánh hai file và báo khác biệt server-only.

* * *
## 8\. Quy tắc phát triển Report
### 8.1 Phát triển report độc lập trước
Thứ tự:

1. Nạp `DemoData/ReportJson/c23_010307_26_20260331.json`.
2. Dựng report Cấp 2-3.
3. Nạp `c1_022580_26_20260722.json`.
4. Dựng report Cấp 1.
5. Nạp `c23_10columns.json`.
6. Test paging 4 cột/trang → 3 runtime pages.
7. Sau đó mới lấy JSON từ PostgreSQL.
### 8.2 Bằng chứng report
Phải tạo:
*   `evidence/05_report_c1.pdf`.
*   `evidence/06_report_c23.pdf`.
*   `evidence/07_report_10columns.pdf`.
*   `evidence/04_report_paging.txt` có danh sách page, ngày, cột đầu/cuối, số cột.
*   Screenshot preview.
*   Log export PDF.

Report phải chứng minh:
*   Header đúng snapshot.
*   Giá trị JSON được render đúng.
*   Mã danh mục đổi ra diễn giải.
*   Nội dung mã hóa đúng nhóm.
*   Nhân viên lấy đúng `manv`/snapshot.
*   10 cột chia thành 3 tờ runtime.
*   Không có `toso` trong database.
*   File JSON vẫn in được khi database tắt.

* * *
## 9\. Quy tắc Form báo cáo
Tối thiểu phải có:
*   Lọc ngày.
*   Lọc tháng/năm.
*   Lọc BN.
*   Lọc khoa.
*   Lọc loại phiếu.
*   Danh sách phiếu.
*   Thống kê mã hóa.
*   Chỉ tiêu sinh hiệu.
*   Audit log.

Mỗi báo cáo phải có:
*   Function đọc riêng.
*   DTO riêng.
*   Grid hiển thị.
*   Nút refresh.
*   Xuất file nếu đã hỗ trợ.
*   Test data và expected result.

* * *
## 10\. Quy tắc tự kiểm thử
### 10.1 Không tuyên bố hoàn thành khi chưa có bằng chứng
Agent chỉ được ghi `DONE` khi:
*   Build thành công.
*   Database migration pass.
*   Function test pass.
*   Form smoke test pass.
*   Report PDF mở được.
*   Paging test pass.
*   Evidence files tồn tại.
*   README chạy lại được.

Nếu không thể chạy do thiếu môi trường DevExpress/Npgsql, ghi `BLOCKED`, nêu chính xác dependency thiếu và vẫn hoàn thành phần có thể kiểm chứng bằng test SQL/unit test.
### 10.2 Mẫu test report bắt buộc

```markdown
## TEST-ID: REPORT-PAGING-001
Input: 10 columns, same date, socot_in=4
Expected: 3 runtime pages [4,4,2]
Actual: ...
Evidence: evidence/04_report_paging.txt, evidence/07_report_10columns.pdf
Status: PASS/FAIL/BLOCKED
```

### 10.3 Regression checklist mỗi lần sửa
- [ ] Migration chạy lần hai.
- [ ] Seed không duplicate.
- [ ] Function insert/update vẫn pass.
- [ ] JSON contract không đổi ngoài changelog.
- [ ] Form C1 không lỗi.
- [ ] Form C23 không lỗi.
- [ ] Report JSON không lỗi.
- [ ] Paging không đổi sai.
- [ ] Audit log vẫn ghi.
- [ ] Docs cập nhật.

* * *
## 11\. Tài liệu phát triển bắt buộc
### `docs/README.md`
*   Mục tiêu app.
*   Phạm vi.
*   Cách chạy nhanh.
*   Tài khoản demo.
*   Dữ liệu mẫu.
*   Link các tài liệu khác.
### `docs/INSTALL.md`
*   Windows prerequisite.
*   .NET Framework 4.5.
*   PostgreSQL 11.
*   Cách tạo database.
*   Cách chạy migration.
*   Cấu hình connection string.
*   Cài DevExpress runtime.
*   Cách chạy app.
*   Lỗi thường gặp.
### `docs/DEVELOP.md`
*   Solution structure.
*   Coding convention C# 5/6.
*   Npgsql 2.2.3 API notes.
*   JSON contract.
*   Repository pattern.
*   Form lifecycle.
*   Report lifecycle.
*   Cách thêm chỉ tiêu mới.
*   Cách thêm danh mục mới.
*   Cách thêm loại phiếu mới.
*   Cách thêm field mới qua migration.
*   Cách chạy unit/integration test.
### `docs/DATABASE.md`
*   Diagram.
*   Bảng và cột.
*   Comment nghiệp vụ.
*   Index.
*   Migration version.
*   Seed data.
*   Xóa mềm.
*   Tháng/năm.
*   Quy tắc không đổi `maso`.
### `docs/FUNCTIONS.md`
*   Danh sách function.
*   Input/output.
*   Mode.
*   Validation order.
*   Error code/message.
*   Test command.
### `docs/FORMS.md`
*   Form list.
*   Form edit.
*   Grid dynamic.
*   Editor mapping.
*   Build JSON.
*   CRUD.
*   Logging.
### `docs/REPORTS.md`
*   JSON input.
*   Report model.
*   Layout C1/C23.
*   Paging.
*   Renderer.
*   Preview/PDF.
*   Test file.
### `docs/TESTING.md`
*   Test matrix.
*   Cách chạy SQL test.
*   Cách chạy unit test.
*   Cách test UI.
*   Cách kiểm tra PDF.
*   Evidence mapping.
### `docs/TROUBLESHOOTING.md`
*   Connection error.
*   Migration error.
*   Missing DevExpress assembly.
*   JSON parse error.
*   Function validation error.
*   PDF font/layout issue.
*   Npgsql compatibility issue.
### `docs/DECISIONS.md`
Mỗi quyết định ghi:

```markdown
## DEC-001: Không lưu toso
Date: 2026-07-26
Context: số tờ phụ thuộc cấu hình in
Decision: sinh runtime trong report
Impact: database không có cột toso
Evidence: ...
```

### `docs/CHANGELOG.md`
*   Version.
*   Date.
*   Change.
*   Reason.
*   Migration.
*   Test evidence.

* * *
## 12\. Quy tắc chứng minh bằng report và evidence
Mỗi chức năng quan trọng phải có 3 lớp chứng minh:

1. **Code:** class/function tồn tại đúng tên.
2. **Test:** test case chạy và có kết quả.
3. **Artifact:** JSON, PDF, screenshot hoặc log cho người khác mở kiểm tra.

Bảng mapping tối thiểu:

| Chức năng | Code | Test | Evidence |
| ---| ---| ---| --- |
| Tạo phiếu | `cs_luu_phieuchamsoc` + form save | INSERT-001 | JSON + query + audit |
| Sửa phiếu | mode UPDATE | UPDATE-001 | before/after JSON |
| Xóa mềm | `cs_delete_soft_phieu` | DELETE-001 | query `xoa=1` |
| Khóa | `cs_lock_phieu` | LOCK-001 | status + log |
| Form động | `CsDynamicCareGrid` | GRID-001 | screenshot |
| Mã hóa | `ReportCodeRenderer` | CODE-001 | PDF footer |
| In C1 | `rptPhieuChamSocC1` | REPORT-C1-001 | PDF |
| In C23 | `rptPhieuChamSocC23` | REPORT-C23-001 | PDF |
| Tách tờ | `ReportPagingService` | REPORT-PAGING-001 | page log + PDF |
| Báo cáo tháng | report function/form | RPT-MONTH-001 | CSV/PDF/screenshot |

* * *
## 13\. Quy trình cập nhật khi phát hiện thiếu requirement
Agent phải:

1. Ghi thiếu sót vào `docs/DECISIONS.md`.
2. Ghi ảnh hưởng đến database/function/form/report.
3. Chọn migration mới, không sửa lịch sử đã chạy.
4. Cập nhật JSON contract nếu cần.
5. Cập nhật test case.
6. Cập nhật evidence.
7. Cập nhật `CHANGELOG.md`.
8. Chạy regression.

Không được:
*   Sửa trực tiếp database bằng tay mà không có script.
*   Đổi tên mã đã dùng trong JSONB mà không migration dữ liệu.
*   Bỏ qua test vì “chỉ là demo”.
*   Đánh dấu pass bằng mắt nếu chưa mở artifact.

* * *
## 14\. Prompt thực thi ngắn gọn cho agent
Copy nguyên khối dưới đây để giao việc:

```plain
Bạn là Senior .NET WinForms + PostgreSQL Engineer. Hãy triển khai app demo phiếu chăm sóc độc lập theo 4 tài liệu: PLAN v3, TECH-01, TECH-02 và AGENT-PROMPT này.

Bắt buộc dùng .NET Framework 4.5, C# 5/6, PostgreSQL 11, Npgsql 2.2.3, DevExpress 17.1, Newtonsoft.Json 13.0.3. Bảng mới bắt đầu cs_. Lưu dữ liệu thời điểm bằng JSONB. Mọi ghi nghiệp vụ qua PostgreSQL function. Không lưu toso, report tự chia tờ theo ngày và socot_in.

Làm theo thứ tự database → seed → function → repository → form → report JSON độc lập → report DB → báo cáo → test → evidence → docs.

Không tuyên bố hoàn thành nếu chưa có build result, migration result, function test result, JSON round-trip, PDF C1, PDF C23, PDF 10 cột/4 cột = 3 page, audit log và README chạy lại được. Nếu thiếu dependency thì ghi BLOCKED, không giả vờ PASS.

Tạo đầy đủ source, database scripts, DemoData, docs và evidence theo đúng tên file trong AGENT-PROMPT. Mỗi thay đổi phải có test và changelog. Cuối cùng xuất báo cáo triển khai gồm: đã làm, chưa làm, blocked, cách chạy, test summary, evidence paths và rủi ro còn lại.
```

* * *
## 15\. Definition of Done cuối cùng
- [ ] Source build được trên môi trường mục tiêu.
- [ ] Database trắng chạy được toàn bộ migration.
- [ ] Migration chạy lần hai không lỗi.
- [ ] Seed data chạy idempotent.
- [ ] PostgreSQL functions có transaction và validation.
- [ ] CRUD form chạy được.
- [ ] Form động sinh đúng từ metadata.
- [ ] JSON round-trip không mất dữ liệu.
- [ ] Audit log có đủ event chính.
- [ ] Report chạy từ JSON khi DB tắt.
- [ ] Report chạy từ DB khi DB bật.
- [ ] Cấp 1 in được.
- [ ] Cấp 2-3 in được.
- [ ] 10 cột, 4 cột/trang tự sinh 3 page.
- [ ] Form báo cáo ngày/tháng chạy được.
- [ ] Có PDF, JSON, log, screenshot làm evidence.
- [ ] Có README/INSTALL/DEVELOP/DATABASE/FUNCTIONS/FORMS/REPORTS/TESTING.
- [ ] Có DECISIONS và CHANGELOG.
- [ ] Có báo cáo cuối cùng phân biệt PASS/FAIL/BLOCKED.