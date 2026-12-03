# Đặc tả mặt bằng kết cấu dầm sàn

Các phương án mặt bằng đã thống nhất ngày 03/12/2026. Tên dự kiến của add-in là **Dầm sàn**, mã nguồn và tài liệu đặt trong `BeamSlab/`. DWG đối chiếu là `File mẫu dầm sàn.dwg` trên Desktop, gồm hai mặt bằng trong Model. Dùng mẫu để đối chiếu cách thể hiện và bố trí tài nguyên.

Trạng thái triển khai được cập nhật tại [bản 0.5.0](RELEASE-0.5.0.md). Các đoạn bên dưới ghi lại yêu cầu và mốc đối chiếu khi người dùng cung cấp mẫu. Đợt 0.4.0 triển khai hộp chọn loại dầm, menu gọn, mặt cắt dầm–sàn, nền xuyên qua sàn, trục trong block, cập nhật CAD và Khôi phục. Nghiệm thu GUI qua Manager được ghi riêng trong manifest gói.

## Phạm vi đợt đầu

- AutoCAD 2021 x64, .NET Framework 4.8 theo môi trường của Móng băng. Dùng Palette WPF riêng theo Axis và một nút Ribbon mở bảng do Manager quản lý.
- Chọn hoặc tạo một mặt bằng tầng, quét hệ trục CAD, chọn loại dầm và nhập cốt mặt trên cùng chiều dày sàn mặc định. Bấm **Bố trí tự động** để tạo dầm theo trục và tự vẽ sàn trong các khoang kín ngay trong cùng thao tác. Sau đó có thể bổ sung dầm ngoài trục, vẽ thêm ô sàn và chỉ định lỗ mở. Chỉnh trên preview, kiểm tra, rồi áp dụng vào CAD.
- Mỗi mặt bằng tầng có dữ liệu, bản nháp và đầu ra riêng. Preview chỉ mở một mặt bằng tại một thời điểm. Nhiều mặt bằng đã áp dụng có thể đặt cạnh nhau trong cùng DWG.
- Lấy FoundationStrip 0.17.0 làm chuẩn cho thao tác vẽ và cách vận hành. Các thao tác tương ứng dùng tên lệnh, thứ tự chọn, cách bắt điểm và phản hồi như Móng băng. Nền trục/cột cung cấp hình tham chiếu và điểm bắt, kể cả khi nằm trong block lồng.
- Lưu dữ liệu và quyền sở hữu đầu ra theo từng mặt bằng trong DWG. Khi áp dụng, kiểm tra revision và thay đổi ngoài dự kiến trên đầu ra, cập nhật trong một transaction. Các đối tượng CAD nền và các mặt bằng khác nằm ngoài phạm vi ghi của giao dịch này.

## Thao tác theo add-in Móng băng

| Thao tác | Cách dùng |
| --- | --- |
| Chọn nguồn | **Nguồn CAD → Quét nhận trục / Chọn lưới trục / Cập nhật trục**. **Nền CAD → Chọn nền / Bỏ nền** đối với nền tham chiếu. |
| Bố trí tự động và vẽ bổ sung | **Bố trí tự động** dùng lưới trục đã nhận để tạo dầm rồi tự vẽ sàn trong các khoang kín từ đường bao dầm. Với dầm bổ sung, **Vẽ Dầm → chọn loại tiết diện → Vẽ trên preview hoặc Chọn điểm CAD**. **Lấy tuyến CAD** dùng khi đã có đường tim hoặc mép dầm, gồm cả tuyến cong. Bắt điểm và Khóa phương bật khi bắt đầu, tắt Khóa phương để vẽ xiên. Esc hủy đoạn chưa chốt hoặc thoát lệnh vẽ. |
| Chọn và chỉnh trên preview | Chọn từ hình hoặc bảng, Ctrl để chọn nhiều. Quét trái sang phải lấy đối tượng nằm trọn, quét phải sang trái lấy cả đối tượng giao khung. Kéo đầu/cuối để chỉnh tuyến dầm, kéo grip giữa để dịch dầm. Pan bằng chuột giữa, zoom tại con trỏ, có **Vừa khung** và **Đến cấu kiện chọn**. |
| Chỉnh thông số và nhãn | Chỉnh theo lựa chọn, hỗ trợ sửa nhiều và **Hoàn tác / Làm lại** bản nháp. Giữ thao tác **Gộp / Tách**, kéo nhãn, thêm nhãn lặp và **Đánh số lại**. Ô sàn và lỗ mở dùng cùng cách bắt điểm và chọn trên preview khi lấy hoặc vẽ đường bao. |
| Lưu và áp dụng | Lưu, mở, đổi tên hoặc nhân bản trong **Quản lý mặt bằng**. **Kiểm tra → Áp dụng vào CAD** ghi đầu ra của mặt bằng đang mở. **Di chuyển mặt bằng** dùng trình tự điểm gốc → quét chọn thêm → điểm đích. Dùng **Khôi phục** để xử lý đầu ra bị sửa hoặc mất liên kết. |

## Cơ chế Áp dụng vào CAD theo Móng băng

Ghi nhận yêu cầu đối chiếu trực tiếp FoundationStrip 0.17.0. Phần này là yêu cầu cho đợt sửa tiếp. BeamSlab 0.3.0 hiện thay toàn bộ block đầu ra mỗi lần áp dụng và đặt cả nhãn, bảng vào block đó.

- **Áp dụng vào CAD** lấy bản nháp đã kết thúc nhập thông số, kiểm tra hình học, revision dữ liệu DWG, liên kết hệ trục, nền và lựa chọn tài nguyên kho. Đối chiếu lựa chọn đã lưu với revision kho hiện hành trước khi ghi.
- Theo Móng băng, hình học mặt bằng nằm trong block hình riêng có điểm chèn và liên kết ổn định. Khi áp dụng lại, tái sử dụng block gốc và định nghĩa hình học của đúng mặt bằng. Nhãn, nhãn lặp và bảng thống kê nằm riêng trong Model, có liên kết theo ID cấu kiện hoặc vai trò đầu ra.
- Các nét được tính lại theo dữ liệu và thiết lập Thể hiện. Nhãn cập nhật nội dung theo cấu kiện, giữ vị trí người dùng đã kéo, góc xoay và định dạng được Móng băng cho phép. Khi đổi tỷ lệ, chiều cao chữ cập nhật theo tỷ lệ mới. Việc đồng bộ vị trí nhãn từ CAD về preview phải dùng liên kết đối tượng.
- Giữ hành vi màu ByBlock của nhóm hình đã được đặt theo cách Móng băng hỗ trợ. Phân biệt phần hình học bị sửa trái với dữ liệu và các chỉnh sửa trình bày được phép để áp dụng lại có kiểm soát.
- Kiểm tra đầu ra theo handle, vai trò và dấu kiểm tra hình học. Nếu block gốc bị MOVE, đổi tỷ lệ, xoay hoặc xóa, đưa người dùng tới **Kết nối lại mặt bằng** hoặc **Khôi phục hình** theo trường hợp. Nhận diện đúng block gốc khi có bản COPY.
- Chỉ xử lý đầu ra của mặt bằng đang mở. Trục và dim trục là dữ liệu nguồn/preview. Hình nền CAD, các mặt bằng khác và chi tiết đã xuất độc lập giữ quyền sở hữu riêng.
- Ghi hình, nhãn, bảng, liên kết và revision trong cùng một giao dịch lệnh CAD. Lỗi giữa chừng hoàn tác cả đợt, gồm cả các đầu ra cũ đã bị xóa trong giao dịch. Sau khi thành công, cập nhật bản đang mở và mặt bằng đã lưu, Regen CAD và báo lưu DWG.
- **Di chuyển mặt bằng**, **Kết nối lại mặt bằng**, **Chọn điểm chèn block**, khôi phục nhãn/bảng và khôi phục hình cần phối hợp với cơ chế áp dụng như Móng băng. Khôi phục toàn hình là thao tác chủ động có xác nhận riêng.

Nghiệm thu bằng chuỗi thao tác áp dụng lần đầu, sửa tiết diện/cốt rồi áp dụng lại, kéo và xoay nhãn trực tiếp trong CAD, đổi tỷ lệ, di chuyển mặt bằng, COPY, xóa nhãn/bảng, khôi phục và Undo/Redo. Kiểm tra không phát sinh đầu ra trùng, giữ block gốc khi cập nhật bình thường và giữ nguyên các mặt bằng khác. Thử lỗi tài nguyên hoặc revision trước khi ghi và lỗi giữa giao dịch để xác minh rollback.

Nguồn đối chiếu gồm `FoundationStrip/src/Host.cs`, `Cad.cs`, `PlanBlock.cs`, `PlanMove.cs` và `AnnotationRecovery.cs`.

### Yêu cầu đã chốt · Menu Khôi phục

Đối chiếu `FoundationStrip/src/PlanMove.cs`, `AnnotationRecovery.cs`, `Cad.cs`, `PlanBlock.cs` và các nhánh điều phối trong `Host.cs`. Đưa menu **Khôi phục** của Dầm sàn về đúng thứ tự trong ảnh mẫu.

| Mục | Hành vi yêu cầu |
| --- | --- |
| **Kết nối lại mặt bằng** | Chọn đúng block hình học gốc đã MOVE trong WCS XY, kiểm tra handle và định nghĩa block. Cập nhật vị trí gốc và liên kết nguồn theo độ dịch thực tế, đồng bộ nhãn còn liên kết. Nếu trục nguồn chỉ di chuyển một phần, yêu cầu cập nhật lại trục. Block xoay hoặc đổi tỷ lệ cần được xử lý trước khi kết nối theo cơ chế tịnh tiến. |
| **Chọn điểm chèn block** | Chọn điểm chèn mới và bù tọa độ đối tượng trong định nghĩa cùng các block reference liên quan để hình giữ đúng vị trí hiện tại. Cập nhật điểm neo và dấu kiểm tra đầu ra. |
| **Nhãn / ghi chú về mặc định** | Đưa nhãn dầm, nhãn sàn, ô chờ và nhãn lặp còn liên kết về vị trí mặc định theo mặt bằng hiện hành. Tạo lại nhãn đã mất theo ID và vai trò. Kiểm tra loại đối tượng trước khi ghi. |
| **Bảng về mặc định** | Đưa bảng còn liên kết về vị trí mặc định và tạo lại bảng đã mất theo thiết lập xuất bảng. |
| **Tất cả nhãn / bảng** | Thực hiện phục hồi nhãn và bảng trong một giao dịch. |
| **Khôi phục hình** | Sau xác nhận, dựng lại hình do mặt bằng sở hữu từ bản dữ liệu đang hiển thị. Giữ thông số cấu kiện, kiểm tra nguồn trục, nền và tài nguyên. Những chỉnh sửa thủ công trên phần đầu ra được dựng lại sẽ được thay theo dữ liệu. |
| **Xóa toàn bộ để làm lại** | Sau xác nhận, xóa cấu kiện, ô sàn, ô chờ và đầu ra thuộc mặt bằng đang mở, kể cả liên kết đầu ra đã mất. Giữ hệ trục, nền, bộ loại và lựa chọn tài nguyên. Các mặt bằng khác có quyền sở hữu riêng. |

Phục hồi riêng nhãn/bảng thao tác trên liên kết đối tượng trong Model và giữ hình học cấu kiện. Dùng cùng điều kiện xử lý bản nháp chưa áp dụng như Móng băng, kiểm tra revision, nguồn và tài nguyên theo từng thao tác. Mỗi thao tác ghi CAD có transaction và hỗ trợ Undo. Chỉ ghi lại revision và cập nhật mặt bằng đã lưu khi giao dịch thành công.

Nghiệm thu MOVE cùng hoặc tách khỏi nguồn trục/nền, nhầm block COPY, đổi điểm chèn, kéo/xóa nhãn, xóa bảng, mất block hình học và Undo/Redo. Kiểm tra các đối tượng ngoài quyền sở hữu và tầng khác. Cơ chế này cần phối hợp cùng đợt sửa **Áp dụng vào CAD** để tách hình học và nhãn/bảng đúng như Móng băng. Hiện là yêu cầu ghi nhận trong đặc tả.

## Bố trí giao diện theo Móng băng

Giữ vị trí và thứ tự của các nhóm chức năng dùng chung theo Palette FoundationStrip 0.17.0.

| Vùng | Bố trí |
| --- | --- |
| Góc trên trái | **Mặt bằng → Quản lý mặt bằng**. Hàng dưới là **Nguồn CAD → Nền CAD → Đọc lại DWG**. Tiếp theo là ba tab **Thông số → Quản lý loại → Tài nguyên CAD**. |
| Thanh trên preview | **Chọn → Vẽ Sàn → Vẽ Dầm → Lấy tuyến CAD → Bố trí tự động → Gộp / Tách → Bắt điểm → Khóa phương → Khung nhìn → Thể hiện → Bộ lọc**. **Vẽ Sàn** dùng vị trí **Vẽ Móng**, chứa thao tác vẽ ô sàn, lấy biên kín và chỉ định ô chờ. Bộ lọc gồm **Tất cả, Dầm, Sàn, Ô chờ**. |
| Thân bảng | Cột trái chứa thông số theo đối tượng đang chọn hoặc chuẩn bị vẽ. Trong **Thông số**, đặt **Cốt mặt trên sàn** và **Chiều dày sàn mặc định (mm)** trên cùng hàng. Preview bên phải, bảng cấu kiện ngay dưới preview. Hình và dòng bảng chọn liên thông. Giữ thanh chia hai vùng. |
| Chân bảng | Trạng thái và thống kê ở trên hàng nút. Bên trái theo thứ tự **Hoàn tác → Làm lại → Xóa chọn → Tiện ích → Khôi phục → Kiểm tra → Xuất**. Bên phải là **Di chuyển mặt bằng → Áp dụng vào CAD**. Menu **Xuất** chứa các mục xuất tương ứng với phạm vi từng đợt. |

### Đề xuất cho bản kế tiếp · Màu và bố cục các bảng xổ

- Dùng cùng giao diện tối của Móng băng cho **Quản lý mặt bằng, Nguồn CAD, Nền CAD, Vẽ Sàn, Vẽ Dầm, Gộp / Tách, Khung nhìn, Thể hiện, Tiện ích, Khôi phục và Xuất**. Popup neo sát nút, hàng lệnh căn trái theo mẫu. Nhóm có lựa chọn dùng ô đánh dấu hoặc ô nhập kiểu Axis.
- Hộp xổ có nền `ToolSurface`, viền `ToolBorder`, chữ `ToolText`, hàng đang chọn hoặc trỏ dùng `ToolSelected`. Giữ vùng focus nhìn rõ khi dùng bàn phím. Dùng cùng theme cho danh sách chọn mặt bằng, bộ lọc và hộp thoại chọn loại hoặc tài nguyên.
- Mở phía dưới nút khi đủ chỗ. Khi nút ở sát mép dưới, đặt bảng lên trên để các mục vẫn đọc được. Bấm ra ngoài hoặc Esc đóng bảng. Nghiệm thu tất cả nhóm nút và hộp chọn ở Palette rộng và hẹp.
- Điều chỉnh theo ảnh so sánh người dùng cung cấp: các menu lệnh như **Vẽ Sàn, Vẽ Dầm, Nguồn CAD, Nền CAD, Gộp / Tách, Khung nhìn, Tiện ích, Khôi phục, Xuất** dùng hàng lệnh gọn như menu Móng băng. Giảm chiều cao hàng và khoảng đệm, chữ căn trái, chiều rộng vừa nội dung. Bỏ cách trình bày mỗi mục thành một nút lớn bo góc có viền riêng. Giữ một viền chung quanh menu và tô nền hàng khi trỏ hoặc chọn. Đối chiếu kích thước với menu gốc ở cùng DPI. Hộp **Thể hiện** tiếp tục dùng ô đánh dấu và ô nhập theo mẫu đã chốt. Đây là yêu cầu ghi nhận cho đợt sửa giao diện tiếp.

### Yêu cầu đã chốt cho bản kế tiếp · Hộp chọn loại để vẽ

Người dùng xác nhận phần **Vẽ Dầm** phải hiển thị bảng như phần Vẽ Dầm của add-in Móng băng. Đối chiếu trực tiếp `FoundationStrip/src/SectionWorkflow.cs`, hàm `ChooseDrawType`, cùng ảnh mẫu người dùng đã cung cấp. Giữ bố cục, màu, thứ tự các trường và luồng chọn loại của hộp gốc. Nội dung tiết diện dùng dữ liệu dầm sàn. Yêu cầu này đang được ghi nhận trong tài liệu, chưa triển khai vào mã add-in.

Ảnh hộp **Chọn loại để vẽ · Dầm riêng** được xác nhận làm mẫu cho cả **Vẽ Dầm** và **Lấy tuyến CAD**. Cả hai hộp đều có ô tìm, danh sách loại, hình mặt cắt, tóm tắt thông số loại, lựa chọn đường nhập theo tim/mép và hình tuyến có điểm đầu cùng mũi tên hướng cuối. Giữ nút **Tạo loại mới** và **Hủy** ở chân hộp. Với **Lấy tuyến CAD**, nút chính là **Chọn tuyến trong CAD**. Khi xác nhận mới chuyển sang chọn Line/ARC/polyline trong CAD. Hủy hộp sẽ kết thúc thao tác trước khi chọn tuyến.

- Nhấn **Vẽ Dầm** mở hộp **Chọn loại để vẽ · Dầm** theo mẫu FoundationStrip. Giữ vị trí nút trên thanh preview. Đưa **Vẽ trên preview** và **Chọn điểm CAD** vào chân hộp để chọn loại và cách vẽ trong một lần mở.
- Phần trên có ô tìm theo tên hoặc kích thước và danh sách loại. Khi đổi dòng đang chọn, hình mặt cắt và tóm tắt `B × H` cập nhật. Ghi nhớ loại vừa dùng theo mặt bằng. **Tạo loại mới** mở chỉnh loại rồi trở lại hộp chọn. **Hủy / Esc** thoát trước khi bắt đầu vẽ.
- Hộp chọn dầm có mục **Đường nhập theo** gồm **Tim dầm, Mép trái, Mép phải**, kèm hình nhìn bằng có điểm đầu và mũi tên về điểm cuối. Trái/phải tính theo hướng điểm đầu → điểm cuối. **Lấy tuyến CAD** dùng lại hộp này, sau đó cho chọn tuyến thẳng hoặc cong.
- Nhánh **Vẽ ô / biên sàn** trong **Vẽ Sàn** dùng cùng bố cục tìm/chọn loại, xem mặt cắt bản sàn và chiều dày. Ô mới dùng cốt chung của tầng và chiều dày mặc định nếu người dùng chưa chọn loại riêng. Chỉ định ô chờ từ ô đã có vẫn theo thao tác riêng trong menu Vẽ Sàn.

### Đề xuất cho bản kế tiếp · Hộp Thể hiện

BeamSlab 0.1.0 đang dùng menu trắng với hai lệnh nền và trục. Đề xuất dùng hộp xổ WPF theo FoundationStrip 0.17.0, mở ngay dưới nút **Thể hiện** trên thanh preview. Dùng theme tối Axis và ô đánh dấu có trạng thái hiện rõ. Có thể thay đổi nhiều lựa chọn trong cùng lần mở hộp.

| Thứ tự từ trên xuống | Lựa chọn đề xuất | Phạm vi tác động |
| --- | --- | --- |
| 1 | **Mã và tiết diện dầm** | Nhãn dầm và nhãn lặp trên preview và đầu ra CAD. |
| 2 | **Mã, cốt và chiều dày sàn** | Nhãn thông số ô sàn trên preview và đầu ra CAD. |
| 3 | **Ký hiệu ô chờ / thông tầng** | Chữ và ký hiệu ô chờ trên preview và đầu ra CAD. |
| 4 | **Hatch sàn và ô chờ** | Hatch của sàn hạ cốt, sàn đổ âm và ô chờ. Giữ đường bao, ranh chênh cốt và dữ liệu khoang. |
| 5 | **Tim dầm** | Tim theo tuyến hình học thật của dầm thẳng hoặc cong. Dùng layer riêng chọn trong **Tài nguyên CAD**. |
| 6–8 | **Nền → Trục → Dim trục** | Các lớp tham chiếu trên preview. CAD giữ nguyên nền, trục và dim đã có. |
| 9 | **Tỷ lệ thể hiện 1 :** | Thay kích thước chữ, ký hiệu và bảng của add-in. Mặc định đề xuất **1:50**. Kích thước dầm, sàn và chiều dài thống kê dùng số đo trong DWG. Hatch tiếp tục theo cấu hình tài nguyên đã chọn. |
| 10 | **Xuất bảng thống kê vào CAD** | Mặc định bỏ chọn. Nếu bật, **Áp dụng vào CAD** tạo hoặc cập nhật bảng của mặt bằng đang mở. Nếu bỏ chọn và áp dụng lại, dọn bảng do chính mặt bằng này đã tạo. Bảng dưới preview luôn dùng để chọn và kiểm tra cấu kiện. |

Nét khuất luôn được thể hiện theo quy tắc đã chốt. Thay đổi lựa chọn cập nhật preview ngay. Những lựa chọn tác động đến hình CAD được ghi vào đầu ra khi bấm **Áp dụng vào CAD**. Đề xuất lưu thiết lập theo từng mặt bằng tầng. Khi mở dữ liệu 0.1.0, mặc định bật các mục hiển thị và bỏ chọn bảng CAD. Khi nghiệm thu, đối chiếu trực tiếp hộp xổ với Móng băng, mở lại hai tầng có thiết lập khác nhau và kiểm tra áp dụng lại không nhân bản bảng.

### Đề xuất cho bản kế tiếp · Ký hiệu và dim trục

- BeamSlab 0.1.0 mới hiển thị đường tim trục. Bổ sung ký hiệu **vòng tròn có tên ở cả hai đầu mỗi trục** và hai hàng dim ngoài lưới, theo ảnh đối chiếu và preview của FoundationStrip 0.17.0.
- Ưu tiên đọc tên đầu trục đã có từ lưới Axis hoặc thuộc tính block CAD. Khi thiếu tên, dùng mặc định `1, 2, 3…` cho trục dọc từ trái sang phải và `A, B, C…` cho trục ngang từ dưới lên trên. Hai đầu cùng trục hiển thị cùng tên.
- Đặt dim **bên dưới** cho các nhịp giữa trục dọc và **bên trái** cho các nhịp giữa trục ngang. Hàng sát lưới ghi từng nhịp, hàng ngoài ghi tổng. Dùng đường gióng, gạch chéo ở đầu dim và chữ xoay theo phương đo. Đo theo giao điểm trục thực để cả lưới xoay vẫn hiện đúng kích thước.
- **Trục** điều khiển tim trục và vòng ký hiệu. **Dim trục** điều khiển riêng các hàng kích thước. Khi **Vừa khung**, chừa chỗ cho phần đang hiển thị để chữ, vòng trục và dim nằm trọn trong preview. Các thành phần này là lớp tham chiếu trên preview. **Áp dụng vào CAD** giữ nguyên trục và dim hiện có trong DWG.
- Nghiệm thu lưới mẫu `1–2–3` và `A–B`. Hàng dưới có nhịp `5000`, `3000` và tổng `8000`. Bên trái có nhịp `4500` và tổng `4500`, theo hai hàng như ảnh. Kiểm tra thêm trường hợp chỉ có một phương trục hoặc một trục thì hiển thị đường và tên đọc được, bỏ hàng dim chưa đủ mốc.

### Lỗi ghi nhận · Nền CAD bị phần tô sàn che trên preview

Đối chiếu `BeamSlab/src/PlanPreview.cs`: nét nền đang vẽ trước phần tô ô sàn và ô chờ, nên phần tô đặc che các nét nguồn bên trong ô như ảnh người dùng cung cấp.

- Điều chỉnh thứ tự render để phần tô sàn/ô chờ nằm dưới nét nền tham chiếu. Nét dầm, ranh sàn, trục, ký hiệu, nhãn và grip chọn vẫn đọc rõ phía trên. Phần tô khi chọn cấu kiện cũng cần giữ nét nền nhìn được.
- Theo yêu cầu bổ sung, màu tô ô sàn dùng độ trong suốt để nhìn xuyên nền CAD. Đề xuất độ đục ban đầu khoảng **20–30%**, áp dụng cho sàn thường, sàn hạ cốt và vùng sàn đáy dầm. Giữ sắc màu phân biệt các vùng, giảm độ đục phần tô khi chọn cấu kiện và giữ viền chọn màu vàng rõ. Ô chờ có phần tô nhẹ riêng khi cần nhận diện. Độ trong suốt này thuộc preview, cấu hình hatch xuất CAD tiếp tục lấy từ tài nguyên đã chọn.
- Nét nền dùng màu hiện trạng theo Móng băng và trọng lượng nét phù hợp để phân biệt với kết cấu đang triển khai. Ô **Nền** trong **Thể hiện** điều khiển riêng các nét này.
- Kiểm tra nền tường, cột và nét CAD nằm trong sàn thường, vùng hạ cốt và ô chờ khi bật/tắt hatch, bật/tắt Nền và chọn cấu kiện. Đây là lỗi render preview, cần giữ liên kết và hình CAD nguồn khi sửa.

Phần này đang được ghi nhận trong tài liệu cho đợt sửa tiếp.

### Yêu cầu đã chốt · Tô chọn và preview mặt cắt dầm sàn

- Chọn cấu kiện từ preview hoặc bảng sẽ có đường bao, nhãn và grip màu vàng, phần hình được tô nhẹ như FoundationStrip. Hình và dòng bảng chọn liên thông. Đối chiếu trạng thái chọn tại `FoundationStrip/src/Preview.cs` và khung `CrossCard` trong `Panel.cs`.
- Khi chọn dầm, mở khung **Tiết diện đang chọn** ở góc dưới trái vùng preview, ngay trên bảng cấu kiện, có nút thu gọn/mở lại như ảnh mẫu Móng băng. Bỏ chọn thì ẩn khung. Hình mặt cắt gồm dầm cùng phần sàn thực sự tiếp giáp hai bên tại vị trí đang xét.
- Mặt cắt lấy đúng B, H, cốt mặt trên dầm, cốt mặt trên và chiều dày của từng vùng sàn. Bổ sung kích thước B/H dầm, chiều dày sàn và cốt cần phân biệt. Hướng trái/phải xét theo tuyến đầu → cuối, có ký hiệu hướng để đọc thống nhất với mặt bằng. Dầm cong xét theo tiếp tuyến tại vị trí mặt cắt.
- Biểu diễn đúng sàn cùng cốt mặt trên dầm, sàn hạ cốt, sàn ở đáy dầm, hai bên khác cốt hoặc khác chiều dày. Bên ngoài biên sàn hoặc ô chờ thể hiện khoảng trống tương ứng. Dùng nét ngắt ở đầu phần sàn minh họa như ảnh mẫu, giữ đúng kích thước và cốt theo phương đứng.
- Một dầm đi qua nhiều vùng có quan hệ mặt cắt khác nhau phải hiện **đủ các dạng mặt cắt** trong cùng khung. Mỗi dạng có ký hiệu và khoảng trục hoặc khoảng cách dọc tuyến áp dụng. Khi cần, khung cho cuộn để đọc các hình. Các đoạn cùng mặt cắt được nhóm lại nhưng vẫn tra được vị trí trên tuyến.
- Chia khoảng xét mặt cắt tại vị trí đổi B/H, đổi cốt dầm, biên ô sàn, đổi cốt hoặc chiều dày sàn và biên ô chờ. Dùng phần sàn thực sự giáp mép dầm tại khoảng đó. Cập nhật các hình sau khi sửa, dời, thêm hoặc xóa dầm và ô.
- Nếu chọn nhiều dầm, ghi rõ dầm đang được xem trong khung, cho chọn dầm trong tập đã chọn và hiển thị đủ các dạng của dầm đó. Tránh dùng hình của một dầm để đại diện sai cho toàn bộ tập chọn.

Nghiệm thu bằng các quan hệ dầm–sàn trong ảnh mẫu, dầm bao có một bên sàn, dầm qua hai vùng cốt khác nhau và dầm giáp ô chờ. Đối chiếu các kích thước trên hình với dữ liệu mặt bằng. Phần này đang được ghi nhận trong đặc tả cho đợt triển khai tiếp.

### Yêu cầu đã chốt · Quét nhận và cập nhật lưới trục trong block

Đọc lại và dùng các hành vi của `FoundationStrip/src/AxisBlocks.cs` cùng `GridReader.cs` làm chuẩn. Các mục **Chọn lưới trục, Quét nhận trục, Cập nhật trục** dùng thống nhất nguồn đã nhận và có khả năng đọc lại lưới nằm trong block nội bộ.

- Quét Line, Polyline và Polyline2d cạnh thẳng hoặc block có trục, kể cả block lồng. Tính đủ phép dịch, xoay và tỷ lệ của từng cấp block, bao gồm tỷ lệ âm hoặc không đều đối với tuyến thẳng. Kiểm tra nét trục nằm trên WCS XY. Giữ phạm vi thực của trục cục bộ.
- Chọn layer chứa tim trục trong hộp nhận. Có **Kiểm tra nhận trục** để xem số lượng và tên trục trước khi **Nhận vào preview**.
- Đọc tên từ ATT đầu trục theo khả năng nhận của Móng băng. Hai đầu cùng trục có tên khác nhau phải báo để kiểm tra. Tên nguồn được dùng cho ký hiệu trục, dim và các vị trí theo trục.
- Lưu liên kết đến đối tượng hoặc block nguồn, layer quét, chữ ký nguồn và thông tin nhận dạng trục. **Cập nhật trục** đọc lại hình và ATT trong block hiện tại, gồm thay đổi hình học bên trong block, vị trí block và tên đầu trục. Giữ tên cũ khi trục tương ứng còn nhận dạng được và nguồn thiếu tên.
- Với lưới do Axis quản lý, đọc lại theo ID lưới và dữ liệu hiện hành như Móng băng. Giữ đường bao người dùng đã chọn khi đường bao còn hợp lệ trên lưới mới.
- Khi nguồn mất hoặc lưới không đủ điều kiện nhận, báo đúng nguồn để người dùng quét lại. Kiểm tra thay đổi nguồn trước khi áp dụng vào CAD. Cập nhật trục làm mới dữ liệu tham chiếu trên preview, người dùng xem lại hoặc chạy **Bố trí tự động** để cập nhật các dầm theo lưới.
- Giữ giới hạn hiện có của Móng băng đối với Xref, block lồng quá sâu và tuyến trục bị hở. Đối chiếu các điều kiện này trực tiếp khi triển khai adapter.

BeamSlab hiện đã có đọc nét trong block và đọc lại theo handle nguồn. Đợt sửa tiếp cần bổ sung đầy đủ nhận tên ATT, lưu layer quét và kiểm tra thay đổi nguồn theo Móng băng. Nghiệm thu block thường, block lồng, sửa ATT, sửa đường trục trong block, di chuyển/quay block, lưới Axis và trường hợp nguồn bị xóa. Phần này đang được ghi nhận trong tài liệu.

## Dầm và đoạn theo trục

- **Bố trí tự động** dùng hệ trục đã quét theo cơ chế Móng băng. Tạo toàn bộ dầm chạy theo các trục trong phạm vi mặt bằng, lấy các giao điểm trục làm mốc đoạn. Dầm tự tạo gom các đoạn thẳng cùng tuyến, liền nhau và cùng tiết diện. Giữ riêng tuyến gốc, mốc trục/gối và đường bao dùng để thể hiện giao dầm–cột, giao dầm–dầm.
- Dầm giữa tự sinh mặc định có **tim trùng trục**. Dầm bao tự sinh mặc định có **mép ngoài trùng trục**, thân dầm nằm về phía trong phạm vi mặt bằng. Cho chỉnh riêng những đoạn cần bám mép cột hoặc lệch theo kiến trúc.
- Điều chỉnh theo mẫu bố trí Móng băng: khoảng cách từ trục đến mép ngoài cột X/Y mặc định **110 mm**, cho người dùng sửa. Giá trị 0 thể hiện mép ngoài dầm trùng trục. Với khoảng khác 0, dịch tim để mép ngoài dầm bám mặt cột. Đầu dầm tại biên ngoài tới mép ngoài dầm bao giao để góc kín, giữ khóa tuyến theo giao điểm trục nguồn khi bố trí lại.
- Khi chạy lại **Bố trí tự động**, chỉ tính lại dầm tự sinh còn dùng thông số mặc định. Giữ dầm vẽ thêm, dầm lấy tuyến từ CAD kể cả dầm cong và các đoạn đã chỉnh riêng. Tính lại ô theo đường bao dầm sau cập nhật, giữ cốt riêng, chiều dày và lỗ mở theo quy tắc tách/nhập ô bên dưới.
- **Vẽ dầm** bổ sung dầm ngoài trục theo tim hoặc mép bằng cách vẽ trên preview, chỉ điểm hoặc lấy tuyến CAD.
- **Dầm cong** được tạo bằng **Lấy tuyến CAD**. Người dùng chọn tuyến đã vẽ trong AutoCAD, chọn loại tiết diện và xác định tuyến là tim hay mép. Với tuyến mép, chọn phía tạo dầm rồi xem hai mép trên preview trước khi chốt. Luồng đầu hỗ trợ cung `ARC` và polyline 2D có đoạn cung, kể cả tuyến có cả đoạn thẳng và cung liên tục.
- Giữ đường cong của tuyến trong dữ liệu và khi xuất mặt bằng. Chiều dài thống kê đo dọc tim dầm. Hai mép cong tham gia xử lý giao dầm, nét thấy/nét khuất và tách/nhập ô sàn như mép thẳng. Nếu bề rộng và bán kính làm mép dầm tự cắt hoặc tạo đoạn suy biến, đánh dấu chỗ lỗi trên preview để chỉnh lại.
- Dầm mới mặc định lấy cốt mặt trên chung của tầng. Cho nhập cốt riêng cho toàn dầm hoặc từng đoạn theo trục. Khi hạ cốt riêng của một ô sàn, giữ cốt các dầm và tính lại nét mặt bằng ở các đoạn tiếp giáp với ô.
- **Đổi tiết diện theo đoạn** cho phép một dầm có nhiều đoạn B×H theo trục. Các đoạn tiếp tục thuộc cùng một dầm.
- **Tách dầm tại trục** tạo hai cấu kiện độc lập. Người dùng xác nhận cách chia và mã. Giữ mã đang dùng khi chỉnh cấu kiện, hỗ trợ **Đánh số lại** khi người dùng yêu cầu.
- Lưu chiều dài toàn dầm và chiều dài từng đoạn theo trục. Nhãn như `D1-3` và `D1-3A` có thể được xác nhận theo cách chia của người dùng. Nhãn lặp gắn với cấu kiện hiện có và số lượng thống kê lấy từ danh sách cấu kiện.

## Tự nhận ô sàn và vẽ bổ sung

- Dò các khoang kín từ mép dầm đã xử lý giao nhau. Cho vẽ hoặc chọn đường biên sàn ở vị trí thiếu dầm biên để khép khoang. Nét tường, tim trục và nét nền CAD dùng để bắt điểm. Chỉ đường biên được người dùng chỉ định mới tham gia khép khoang.
- Trong cùng lượt **Bố trí tự động**, tạo dầm trước rồi lấy các khoang kín để vẽ ô sàn ngay trên bản nháp preview. Cho vẽ thêm đường bao kín trên preview hoặc chọn polyline kín trong CAD, hỗ trợ cạnh thẳng và cung từ polyline CAD.
- Khi thêm, dời hoặc xóa dầm, tính lại các khoang liên quan từ mép dầm đã xử lý giao nhau. Nếu một ô mới tương ứng duy nhất với một ô cũ, cập nhật đường bao và giữ mã, chiều dày, cốt riêng, hatch.
- Khi dầm mới tạo vách khép kín chia một ô thành nhiều khoang, tự tách ô theo hai mép dầm trên preview. Dầm kết thúc bên trong ô và còn lối thông giữ một ô. Các ô con kế thừa cốt mặt trên, chiều dày, loại sàn và hatch của ô gốc. Mỗi ô con là một đối tượng riêng. Giữ vị trí lỗ mở và tính phần diện tích lỗ thuộc từng ô để tránh tính trùng.
- Khi xóa dầm phân cách và các khoang thông nhau, tự liền đường bao trong phạm vi biên sàn còn lại. Nếu các ô có cùng cốt, chiều dày, loại và hatch thì tự hợp thành một ô. Nếu khác thông số, hiển thị đường bao sau khi bỏ dầm và giữ ranh giữa các vùng thông số cho đến khi người dùng xác nhận lấy thông số chung hoặc giữ các vùng riêng.
- Với ô vẽ tay, giữ biên ngoài người dùng đã vẽ và xử lý tách hoặc nhập trong phạm vi biên đó. Biên được chỉ định độc lập vẫn tham gia phân khoang sau khi xóa dầm. Đánh dấu phần biên chưa khép hoặc lỗ mở giao với dầm để người dùng kiểm tra trên preview.
- Một thao tác thêm, dời hoặc xóa dầm và các thay đổi ô đi kèm thuộc cùng một bước **Hoàn tác / Làm lại**. Kiểm tra đầu mút dầm theo quy tắc bắt điểm và giao hình trước khi công nhận khoang kín.
- Mỗi mặt bằng có cốt mặt trên sàn chung và chiều dày sàn mặc định. Ô sàn tự sinh và ô vẽ thêm mặc định kế thừa cả hai giá trị. Cho nhập cốt mặt trên riêng hoặc độ hạ so với cốt chung, kèm chiều dày riêng khi cần. Phân loại hạ cốt hoặc đổ âm đáy dầm theo chỉ định của người dùng và lấy cốt mặt trên do người dùng nhập.
- Người dùng xác định khoang hoặc đường bao nào là ô chờ thang, thông tầng hay lỗ mở khác. Thể hiện phạm vi, kích thước, ký hiệu và hatch phù hợp. Khi lỗ cắt vào dầm hoặc vươn ngoài phạm vi sàn, đánh dấu trên preview để người dùng xác nhận hoặc chỉnh hình. Diện tích hữu ích trừ phần lỗ nằm trong ô.
- Phạm vi ô thang đợt đầu dừng ở đường bao và ký hiệu. Chiều lên, chiếu nghỉ và hình cầu thang sẽ được xem xét cùng phần chi tiết.

## Nét thấy, nét khuất và đường ranh

Mặt bằng nhìn từ trên xuống. Xét từng đoạn thực giao trong hình chiếu theo cốt mặt trên và mặt dưới của dầm, cột, sàn. Preview và CAD dùng chung kết quả tính nét.

| Trường hợp | Cách thể hiện |
| --- | --- |
| Dầm và sàn cùng cốt mặt trên | Bỏ cạnh nội bộ giữa hai phần liền mặt. Mép ngoài là nét thấy. Mép dầm nhô dưới đáy sàn và bị sàn che là nét khuất. Nếu hai dầm nối liền dưới sàn tại nút T, vẽ đường bao nét khuất hình chữ T, bỏ đoạn mép nội bộ giữa hai mép dầm nhánh. |
| Dầm bao cùng cốt mặt trên với sàn | Mép ngoài công trình là nét liền. Mép phía sàn bị che là nét khuất, chuyển sang nét liền tại đoạn lộ trong ô chờ. Nếu mép ngoài dầm trùng mép sàn, chỉ xuất một nét. |
| Dầm cao hơn mặt sàn | Mép phần dầm nhô lên là nét thấy. Một tuyến qua nhiều ô được xét theo từng vùng cốt và có thể chuyển loại nét tại ranh ô. |
| Dầm thấp hơn mặt sàn | Đoạn bị sàn che là nét khuất. Phần lộ trong lỗ mở hoặc ngoài biên sàn là nét thấy. |
| Giao dầm–dầm hoặc dầm–cột | Xử lý che nét theo phần hình chiếu thực giao. |
| Hai ô khác cốt mặt trên | Giữ một đường ranh chênh cốt. |
| Hai ô cùng cốt mặt trên nhưng khác chiều dày | Giữ ranh phân vùng trên layer riêng. |
| Hai ô cùng cốt và chiều dày | Bỏ nét ranh kết cấu. Giữ dữ liệu và nhãn riêng theo từng ô nếu đã đặt. |
| Biên lỗ mở trùng mép dầm | Xuất một nét tại đoạn trùng, dùng vai trò mép dầm phù hợp. |

Luôn thể hiện nét khuất theo quy tắc hình học trên preview và đầu ra CAD. Tab **Tài nguyên CAD** cho chọn layer theo vai trò nét thấy, nét khuất, ranh chênh cốt, ranh đổi chiều dày, biên lỗ mở. Liên kết layer, hatch, kiểu chữ và block theo ID tài nguyên qua Reader V1. Đối chiếu chú giải mẫu khi thiết lập hatch sàn hạ cốt, sàn đổ âm đáy dầm và ô chờ thang/thông tầng.

Nhãn sàn thể hiện cốt mặt trên và chiều dày. Đối chiếu `CAO_DO` và `C_DAY_SAN` trong DWG mẫu. Nhãn dầm có mã và tiết diện theo cách trình bày của mẫu `GC_MBKC`. Bảng mặt bằng lấy chiều dài, số lượng và diện tích từ dữ liệu cấu kiện.

## Tiêu chí kiểm tra mặt bằng

1. Nhập cốt mặt trên và chiều dày sàn mặc định rồi bấm **Bố trí tự động** một lần. Kiểm tra preview có cả dầm theo trục và sàn trong các khoang kín, ô tự sinh nhận đúng cốt và chiều dày. Kiểm tra khép biên ngoài bằng đường biên do người dùng chọn và vẽ thêm một ô có cạnh cung.
2. Vẽ dầm nối hai biên và kiểm tra ô tự tách theo mép dầm, các ô con nhận đúng cốt và chiều dày. Thử dầm dừng giữa ô, dầm xiên, ô có cạnh cung và lỗ mở gần nút giao. Xóa dầm và kiểm tra các ô cùng thông số tự liền, các vùng khác cốt hoặc chiều dày giữ ranh chờ xác nhận. Kiểm tra ô vẽ tay giữ biên ngoài, Hoàn tác/Làm lại khôi phục đồng bộ dầm và ô, lỗ mở giữ đúng vị trí và diện tích sau trừ lỗ.
3. Quét hệ trục và tạo toàn bộ dầm theo các trục trong phạm vi mặt bằng. Bổ sung một dầm ngoài trục. Kiểm tra dầm gom qua nhiều trục, đổi tiết diện theo đoạn khi vẫn giữ một mã, sau đó tách một phần thành cấu kiện độc lập. Thêm nhãn lặp và đối chiếu số lượng.
4. Hạ riêng một ô sàn và kiểm tra cốt dầm giữ nguyên trong khi nét được tính lại. Đối chiếu preview và CAD tại giao dầm–cột, nút T khi hai dầm và sàn cùng cốt, dầm bao cùng cốt sàn, ranh đổi chiều dày và lỗ mở trùng mép dầm.
5. Lưu hai mặt bằng, đặt cạnh nhau trong cùng DWG, lần lượt mở và sửa từng mặt bằng. Áp dụng một mặt bằng, đối chiếu quyền sở hữu đầu ra, lưu và mở lại DWG.
6. Đối chiếu bố trí các nút, tab và thao tác chuột trong AutoCAD với Móng băng. Kiểm tra quét trục, chọn loại và vẽ dầm bằng cả preview lẫn điểm CAD, nhập tuyến CAD, bắt điểm, khóa phương, Esc, quét chọn hai chiều, kéo đầu/cuối, kéo nhãn, hoàn tác và áp dụng.
7. Lấy một cung CAD làm tim dầm và một polyline có cung làm mép dầm. Kiểm tra chiều rộng, chiều dài dọc tim, đầu ra giữ đường cong và ô sàn có biên cong tự tách khi thêm dầm, tự liền khi xóa dầm phân cách.
8. Kiểm tra dầm giữa có tim trùng trục và dầm bao có mép ngoài trùng trục, thân nằm phía trong. Chạy lại **Bố trí tự động** sau khi thay thông số mặc định, vẽ thêm dầm, lấy dầm cong từ CAD và chỉnh riêng một đoạn dầm bao. Kiểm tra các đoạn mặc định được cập nhật, các đoạn chỉnh riêng được giữ và ô sàn giữ cốt riêng, chiều dày, lỗ mở khi tính lại theo biên mới.

## Xuất chi tiết ở đợt sau

Giữ luồng của Móng băng gồm chọn cấu kiện, chọn mẫu tương thích, kiểm tra dữ liệu, chọn điểm đặt rồi chèn cả đợt vào DWG. Giữ cơ chế quản lý phiên bản mẫu, tài nguyên CAD và liên kết ATT/FIELD. Việc phân loại dầm theo **vẽ chi tiết** hoặc **vẽ mặt cắt**, cách điền ATT `CD` theo chiều dài toàn dầm hay từng đoạn và mẫu riêng cho sàn/lỗ mở sẽ chốt ở đợt chi tiết.

[Mặt bằng FoundationStrip](../../FoundationStrip/docs/RELEASE-0.17.0.md) · [Xuất chi tiết FoundationStrip](../../FoundationStrip/docs/DETAIL-EXPORT.md) · [Chuẩn Manager](../../Quy%20Tac%20Trien%20Khai%20Addin/ADDIN-MANAGER-STANDARD.md) · [Chuẩn giao diện Axis](../../Quy%20Tac%20Trien%20Khai%20Addin/ADDIN-UI-STANDARD.md) · [Chuẩn sử dụng thư viện](../../Quy%20Tac%20Trien%20Khai%20Addin/LIBRARY-CONSUMER-STANDARD.md)
