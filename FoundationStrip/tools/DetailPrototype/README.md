# Hai mẫu chi tiết móng thử nghiệm

Dùng hai cụm mẫu có tiêu đề handle `77EF` (cân) và `7AD5` (lệch) trong `Mau Ket cau mong.dwg`, SHA256 `D52AA60407A0F2CFA9E1B65A368DB05785DDC2DD3537AA61096D5BE686B8414C`.

Các cụm gốc có B=900, b=300, H=600, dày mép=200, dày chân=400 và lót=100 mm. Hình phóng 4 lần, DIM dùng hệ số 0,25. Mẫu lệch có mép trái cố định và đế mở sang phải.

`Run.ps1` tạo hai DWG độc lập, giữ các đối tượng được FIELD tham chiếu, co kéo polyline/DIM/leader/hatch, cập nhật mã, chiều dài, số lượng và cao độ. Hình được mở lại hai lượt để cập nhật chuỗi FIELD có bộ nhớ đệm. Kết quả gồm DWG, dữ liệu đầu vào và biên bản đo hình học/kiểm tra FIELD. Script từ chối ghi đè thư mục đầu ra.

Chạy với AutoCAD 2021 và .NET Framework 4.8 đã có trên máy.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\FoundationStrip\tools\DetailPrototype\Run.ps1 -TemplateFile 'C:\Users\QuangTB\Desktop\File mẫu mong\Mau Ket cau mong.dwg' -OutputDirectory 'E:\0.QuangAnh.Dev\Addin_Autocad\FoundationStrip\work\detail-prototypes\new-pair'
```

Mốc đầu tiên là `%%p0.00`, hiển thị ±0.00 trong CAD. Hai khoảng cao độ mặc định chung là từ cốt sân lên cốt 0.00 (`YardToZero=450`) và từ cốt sân xuống mặt trên dầm móng (`YardToBeam=450`). Khi đó cốt sân −0.450, mặt dầm −0.900 m. Bốn phạm vi co kéo gồm hai khoảng này, chiều cao móng H và rộng đế B. Dày mép, dày chân và chiều dài vẫn nhập riêng.

Xuất nhiều móng bằng `-DataFile ./FoundationStrip/tools/DetailPrototype/batch-example.json`. Tệp gồm `Defaults` áp dụng chung và danh sách `Footings`. Mỗi móng có thể ghi đè `YardToZero`, `YardToBeam` hoặc cả hai. Giá trị vắng mặt kế thừa mặc định. Xóa giá trị ghi đè để trở lại dùng chung. Mỗi móng tạo một DWG độc lập, cùng thư mục kết quả. Bộ đầu vào hiện được truyền qua tham số script và JSON. Luồng bảng nhập và đặt chi tiết vào DWG hiện hành đã tích hợp từ 0.5.0; script này là bộ dựng/kiểm thử DWG tạm.

Chấm thép ngang được tạo lại theo số lượng do FIELD `SL` của tag thép gốc tính từ DIM rộng đế và bước thép. Các chấm chia đều theo bề rộng, cách mép nửa bước chia. Bộ xuất dùng trực tiếp kết quả FIELD của mẫu, giữ liên kết tag với DIM. Bước nhập được cập nhật vào công thức và ATT ghi chú bước thép.

Vùng hatch có hình học giữ nguyên dùng trực tiếp hatch nguồn. Vùng lót thay đổi được dựng lại theo đường bao đã co kéo, bỏ đỉnh đóng trùng và các cờ loop kế thừa. Với tường móng thay đổi chiều cao, bộ xuất tạo hatch ANSI31 mới liên kết với polyline biên, giữ lớp, góc và bước nét thực tế của nguồn. Điều này tránh dùng lại dữ liệu nét hatch đã bị cắt từ hình cũ. Ba đường bao và bước nét hatch được kiểm tra sau lưu/mở lại. `Render.cs` xuất PNG bằng bộ máy plot của AutoCAD để kiểm tra phần tô thật sự hiển thị.

Phạm vi hiện tại dành cho hai cụm đã hiệu chỉnh. Rộng dầm giữ 300 mm. Tag thép giữ đúng block động `DH_TAGTHEP`/`DH_TAGTHEP2`, định nghĩa nguồn, tên ATT và các tham số động. Bộ xuất dịch nguyên tag theo điểm đầu dẫn chính, AutoCAD tự dịch ATT cùng block. Các liên kết FIELD tới DIM/ATT nguồn được giữ. Các bản thử chuyển tag thành `FSM_DETAIL_TAG_*` đã bị thay thế bởi cách giữ tag gốc này. Số lượng và đường kính thép dùng dữ liệu/công thức của mẫu.

FIELD được kiểm tra bằng AutoCAD Core Console, cùng kích thước đường bao sau co kéo và lưu/mở lại. Script đối chiếu tên tag, trạng thái động, toàn bộ tham số động, tên ATT và đối tượng mà FIELD tham chiếu với nguồn. Kiểm tra vị trí ATT ký hiệu thép/cao độ so với block sau khi dịch. Kiểm tra render của cả mẫu dùng cao độ chung và mẫu sửa riêng cao độ.

## Mẫu dầm 0.6.0

Template beam30: tiêu đề A377 (giữa), A1DB (biên), H nguồn600; beam22: A6BE (giữa), A526 (biên), H nguồn300. Cột Side chọn giữa0/biên±1 theo hướng mẫu. Template stair: tiêu đề B30A, H nguồn300, mặt trên ±0.00. Giữ bệ330×140 và lót530×100 theo xác nhận. Cập nhật H/L/TopLevel/Spacing; DM thêm Lean/Overhang. BeamTop TopLevel dùng mm. Kiểm tra đủ3 tag động/2 hatch cho mỗi dầm, so sánh ATT tags, tham số động, đồ thị FIELD và cos sau lưu/mở. Các mã MTEXT nhận diện tài nguyên như DM22X30KHCT được bỏ khỏi bản vẽ đầu ra, ghi chú thép chờ bản thang giữ nguyên.
