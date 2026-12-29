# Vimar BoQ Composer

Ứng dụng Windows đọc bảng dự toán Excel, tải ảnh thiết bị từ Vimar, ghép từng bộ công tắc hoặc ổ cắm và chèn ảnh vào cột bạn chọn trên một bản sao.

## Sử dụng

1. Tải [bản phát hành mới nhất](https://github.com/datsrt02/vimar-boq-composer/releases/latest). Chọn `VimarComposer.exe` để chạy ngay hoặc giải nén gói Windows có kèm hướng dẫn và quy tắc.
2. Mở ứng dụng trên Windows x64 có .NET Framework 4.8, nhập mật khẩu đã được cấp và chọn tệp `.xlsx`.
3. Chọn trang tính. Chọn hoặc nhập **Cột mã**, **Cột số lượng** và **Cột chèn ảnh** theo mẫu Excel, rồi bấm **Phân tích và ghép**. Dùng các phím mũi tên để đổi vị trí thiết bị trong từng mặt che.
4. Chọn **Chất lượng ảnh** rồi bấm **Lưu PNG** cho bộ đang xem hoặc **Xuất Excel mới** cho cả trang tính. Chọn tên tệp Excel chưa tồn tại. Ứng dụng giữ nguyên bản gốc.

### Chất lượng ảnh trong v1.2

| Mức | Chiều rộng và chiều cao so với ảnh ghép | Khi nào nên dùng |
| --- | --- | --- |
| Cao (mặc định) | 100% | Giữ nguyên ảnh như v1.1 để xem chi tiết |
| Trung bình | 60% | Giảm dung lượng khi chia sẻ bảng dự toán |
| Thấp | 30% | Ưu tiên tệp nhỏ khi có nhiều ảnh |

Số pixel dưới ô chọn cho biết kích thước ảnh sẽ lưu của bộ đang xem. Các tỷ lệ trên áp dụng cho từng chiều, còn dung lượng thực tế tùy nội dung ảnh. Bạn có thể đổi mức và xuất lại mà không cần ghép lại. Ảnh xem trước giữ nguyên độ phân giải. Trong Excel, vị trí và kích thước hiển thị giữ nguyên ở cả ba mức. Ảnh cũ được giữ lại sẽ không bị giảm độ phân giải.

### Cảnh báo lệch số M từ bản 1.1

Nếu tổng số M của thiết bị theo số lượng đã nhập khác số M của mặt che, ứng dụng tô vàng bộ đó và hiện **Lệch số M**. Với nhiều mặt che, ứng dụng kiểm tra riêng từng cụm. Chọn bộ để xem số M và vị trí cần sửa.

Bản Excel mới tô vàng từ cột A đến cột chèn ảnh của cả bộ lệch M bằng định dạng có điều kiện. Nếu cột mã hoặc số lượng nằm sau cột ảnh, cột đó cũng được tô vàng. Có thể xuất chỉ để đánh dấu lỗi dù chưa có ảnh nào ghép thành công. Các lỗi khác như thiếu mặt che hoặc tải ảnh thất bại giữ nguyên màu. Sau khi sửa dữ liệu, mở lại tệp, phân tích và xuất bản mới để cập nhật cảnh báo.

## Dữ liệu đầu vào

| Cột mặc định | Nội dung |
| --- | --- |
| A | Số thứ tự của bộ thiết bị |
| B | Mã sản phẩm. Dùng định dạng Text để giữ số 0 đầu mã và hậu tố |
| C | Tên thiết bị, có thể kèm số module như 1M hoặc 2M |
| D | Số lượng thành phần trong một bộ |
| I | Vùng chèn ảnh |

Ví dụ, nếu mã nằm ở E, số lượng ở I và vùng ảnh ở J, chọn lần lượt **E**, **I**, **J**. Có thể nhập trực tiếp tên cột từ A đến XFD. Ba cột phải khác nhau. Mỗi lần đổi cột, hãy phân tích lại trước khi xuất. **Thay ảnh cũ** chỉ áp dụng trong cột ảnh đang chọn, ở các bộ đã ghép thành công.

Mỗi bộ cần ô gộp dọc ở cột chèn ảnh hoặc cột A. Nếu dùng A cho mã hoặc số lượng, gộp dọc ở cột chèn ảnh. Nếu dùng C cho mã, số lượng hoặc ảnh, ứng dụng tra số M theo mã, quy tắc và thông tin Vimar. Khi một bộ có nhiều mặt che, tách các cụm bằng dòng trống ở cột mã. Xem [hướng dẫn](Huong-dan.txt) và [quy tắc nhận diện](VimarRules.txt) trước khi thay đổi mẫu.

## Ảnh và kết nối

Ứng dụng cần Internet để tra mã sản phẩm và tải ảnh từ www.vimar.com. Ảnh chỉ được giữ trong RAM khi xử lý. Tệp Excel và bảng giá ở lại trên máy. Nếu Vimar từ chối yêu cầu, chờ một lúc rồi bấm **Thử lại ảnh lỗi** để giữ các bộ đã ghép xong.

Mật khẩu kiểm soát việc mở ứng dụng. Tệp Excel và ảnh xuất ra không được mã hóa bằng mật khẩu này. Bản Windows chưa ký số.

## Biên dịch và kiểm thử

Dùng PowerShell trên Windows x64 có .NET Framework 4.8. Chạy từ thư mục gốc của kho.

```powershell
.\build.ps1
.\build.ps1 -Rules
.\NewTests.exe
```

Lệnh đầu tạo `VimarComposer.exe`. Hai lệnh tiếp theo kiểm tra quy tắc mà không cần mạng. Xem [BUILD.txt](BUILD.txt) để kiểm thử tải ảnh, ghép ảnh và tạo lại biểu tượng ứng dụng.
