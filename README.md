# Vimar BoQ Composer

Ứng dụng Windows đọc bảng dự toán Excel, tải ảnh thiết bị từ Vimar, ghép từng bộ công tắc hoặc ổ cắm và chèn ảnh vào cột I của một bản sao.

## Sử dụng

1. Tải [bản phát hành mới nhất](https://github.com/datsrt02/vimar-boq-composer/releases/latest). Chọn `VimarComposer.exe` để chạy ngay hoặc giải nén gói Windows có kèm hướng dẫn và quy tắc.
2. Mở ứng dụng trên Windows x64 có .NET Framework 4.8, nhập mật khẩu đã được cấp và chọn tệp `.xlsx`.
3. Chọn trang tính, bấm **Phân tích và ghép**, rồi kiểm tra ảnh xem trước. Dùng các phím mũi tên để đổi vị trí thiết bị trong từng mặt che.
4. Bấm **Xuất Excel mới** và chọn tên tệp chưa tồn tại. Ứng dụng giữ nguyên bản gốc.

## Dữ liệu đầu vào

| Cột | Nội dung |
| --- | --- |
| A | Số thứ tự của bộ thiết bị |
| B | Mã sản phẩm. Dùng định dạng Text để giữ số 0 đầu mã và hậu tố |
| C | Tên thiết bị, có thể kèm số module như 1M hoặc 2M |
| D | Số lượng thành phần trong một bộ |
| I | Vùng chèn ảnh |

Mỗi bộ cần ô gộp dọc ở cột I hoặc A. Khi một bộ có nhiều mặt che, tách các cụm bằng dòng trống ở cột B. Xem [hướng dẫn](Huong-dan.txt) và [quy tắc nhận diện](VimarRules.txt) trước khi thay đổi mẫu.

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
