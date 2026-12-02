# Bàn giao lỗi đặt vị trí CAD và mất hình — 02/12/2026

**Chưa sửa xong. Dừng triển khai theo yêu cầu người dùng để chuyển máy.** Không tự cập nhật gói cài hoặc thay bản vẽ khi tiếp tục.

## Phản ánh và bằng chứng

- Người dùng chọn được điểm bằng **Đặt vị trí CAD**, nhưng sau **Áp dụng** hình không di chuyển; tiếp đó phản ánh mất hình triển khai.
- Quan sát dòng lệnh bản 0.14.0: có prompt `Chọn mốc đặt mặt bằng (mốc 0,0 của preview)`, sau đó `Regenerating model.` và `FoundationStrip: The given key was not present in the dictionary.` Có lần trước đó báo `Chưa có móng`.
- Chưa thu được stack trace của lỗi dictionary. Không kết luận mốc đặt là nguyên nhân tự xóa dữ liệu. `Regenerating model` không phải bằng chứng transaction addin đã thành công.
- Manager đang chọn FoundationStrip **0.14.0 / adcbdc4ed0db**, StructuralDetails **0.2.0 / e6d36729a8e0**. Hai gói niêm phong nằm trong kho `Tools/dotnet/_Development/<addin>/versions/...`; không ghi đè chúng.

## Trạng thái dữ liệu đã đọc trực tiếp

1. Trong phiên CAD trước khi đóng, `ban ve kien truc 01-12-2026.dwg` ở Desktop có schema 8, revision 23, **18 cấu kiện / 231 output**. Đã giữ nguyên JSON đọc từ Xrecord trong bộ nhớ. Lúc kiểm tra, tất cả 231 handle còn tồn tại; tọa độ nền liên kết `1FDAD` trùng dữ liệu lưu. Kiểm tra domain trên snapshot không báo lỗi. Chưa kiểm tra toàn bộ signature output qua API native trong DWG này.
2. Phiên mới chỉ mở `Mau Ket cau mong.dwg` trong kho kết cấu. Lần đầu không có Xrecord FoundationStrip. Sau các thao tác tiếp theo, Xrecord có schema 9, revision 7, **0 cấu kiện / 0 output**, `GeometryReference=null`, `GeometryDefinition=BC88`, `Origin=(534970.83945029, 2689.9642286424014)`, `Placed=true`. Không có danh sách mặt bằng đã lưu. File khi khảo sát chưa được lưu.
3. Trạng thái reference rỗng/definition còn có thể xảy ra sau `Cad.Clear`; nhật ký Manager chỉ ghi FSMACTION, không ghi tên action nên **chưa xác nhận thao tác nào đã dẫn đến trạng thái này**.

## Dữ liệu phục hồi đã giữ

Bản sao nằm trong kho Manager, đường dẫn tương đối từ warehouse đang kết nối:

`Tools/dotnet/_Development/FoundationStrip/recovery-records/20261202-placement/`

- `snapshots/architecture-live-18-members.json`: snapshot quan trọng nhất, 18 cấu kiện đọc từ phiên cũ trước khi đóng CAD.
- Các snapshot trạng thái hiện tại, bản sao DWG/BAK/SV$ đã lấy chỉ đọc, `inputs.json` với nguồn/hash/thời điểm, và báo cáo `survey.json`.
- `survey.json`: Desktop DWG và một số bản tự lưu cũ không có Xrecord; các bản tự lưu đọc được ở phiên mới có 0 cấu kiện. Một số bản sao BAK báo eFilerError/eDwgObjectImproperlyRead/eNullHandle trong Core. **Chưa kết luận file nguồn bị hỏng** và chưa thực hiện RECOVER lên file gốc.
- `archive-index.json` là danh sách hash của bộ lưu. Giữ riêng dữ liệu này ngoài Git; không đưa DWG công trình, profile CAD hoặc dữ liệu riêng vào package DLL.

Không có bước phục hồi ghi vào DWG công trình trong phiên chẩn đoán này. Không lưu đè DWG/SV$/BAK gốc. Snapshot JSON 18 cấu kiện chưa được dựng thành bản vẽ phục hồi để người dùng duyệt.

## Mã nguồn và kiểm tra

- `Host.cs`: action `place` chỉ chọn một điểm, gán trực tiếp `Draft.Origin`, bật `Placed`, rồi quay về. Phải Apply mới cập nhật CAD. Đây là offset của tọa độ preview, không phải thao tác MOVE chọn điểm gốc/đích. Với tuyến nhập từ CAD ở tọa độ lớn, một điểm chọn tùy ý có thể làm hình đi xa.
- `Cad.ApplyCore`: kiểm tra revision, trục/nền, Normalize/Validate, dựng hình, lưu Xrecord trong một transaction. Lỗi trước commit phải rollback; cần lấy stack trace thay vì chỉ đoán lỗi.
- `Panel.Change/Flush`: cần kiểm tra thêm event cập nhật Draft/selection và lỗi dictionary trước/sau chọn điểm. `Request/FSMACTION` đi qua Manager; chưa có kiểm thử trực tiếp prompt + focus + pending action trên GUI.
- Bổ sung `tests/AutoCAD/PlacementTests.cs`, lệnh **FSMPLACETEST**. Chạy `tools/Test-Placement.ps1` tạo DWG giả lập riêng, không dùng DWG công trình. **PASS**: mốc khác 0 trên mặt bằng tọa độ lớn dịch đúng block và nhãn, giữ reference/definition. Kết quả này chỉ chứng minh bộ dựng hình; không chứng minh luồng bấm nút GUI đã đúng.
- Bổ sung `tools/RecoverySurvey.cs` và `tools/Survey-Recovery.ps1`, lệnh **FSMSURVEYRECOVERY**, chỉ đọc các bản sao đã giữ; không SaveAs hoặc Apply. Công cụ này được liên kết vào assembly chẩn đoán AutoCADTests, không đưa vào DLL sản phẩm.
- Build assembly chẩn đoán đạt. Bản phát hành 0.14.0 trước đó đạt 186 domain, 38 native workflows, WPF; StructuralDetails đạt 28 protocol/WPF và xác minh 16 mẫu cũ + 6 MC. Chưa chạy lại toàn bộ suite trong phiên chẩn đoán này; chưa phát hành bản sửa vị trí.

## Tiếp tục trên máy khác

1. Pull commit này, đọc AGENTS/tiêu chuẩn và warehouse.local.json của máy mới. Dùng đường dẫn kho tương ứng, không chép nguyên ổ E/F của máy cũ.
2. Mở hồ sơ recovery từ kho; kiểm tra hash, ưu tiên giữ snapshot 18 cấu kiện. Tạo **bản phục hồi riêng** để đối chiếu, không áp dụng thử trực tiếp vào bản gốc. Xác nhận với người dùng mặt bằng cần phục hồi thuộc file nào.
3. Tái hiện UI Đặt vị trí → Apply, thu đầy đủ stack trace/action/document/revision/Origin trước và sau. Kiểm tra lỗi dictionary làm rollback hay xảy ra trong Refresh/Flush sau cập nhật.
4. Kiểm tra đặt lần đầu/đặt lại, tuyến tọa độ CAD lớn, UCS khác World, Esc hủy, Undo/Redo, đổi DWG, reload palette và block COPY. Cân nhắc thao tác chọn điểm gốc → điểm đích cùng phản hồi rõ mốc chờ áp dụng; chưa triển khai thay đổi hành vi này.
5. Sau khi sửa, build/test trên fixture riêng, tăng patch version, niêm phong build mới. Không sửa gói 0.14.0 đã bàn giao, không đổi Manager catalog bằng tay.

Git chỉ chứa mã nguồn, công cụ chẩn đoán và hồ sơ bàn giao; `plot.log` có thay đổi từ trước, `.tools` và các thư mục `work` được giữ ngoài commit.
