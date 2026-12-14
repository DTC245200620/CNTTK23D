# Bài 5 – Giao tiếp với gRPC

Ngô Thị Như Quỳnh – DTC245200620

## Cách chạy

Cần .NET 10 SDK. [CalcGrpc](CalcGrpc/README.md) có lệnh chạy riêng cho bốn phép tính và luồng bảng cửu chương ở cổng 5200.

Với EduSubmit, mở terminal tại `Bai5` và chạy:

```powershell
cd GrpcSubmissionSystem
dotnet build GrpcSubmissionSystem.slnx
dotnet run --project src/Grading.GrpcService --no-build
```

Terminal 2 và 3, cùng đứng tại `Bai5/GrpcSubmissionSystem`:

```powershell
# Terminal 2: API nhận bài
dotnet run --project src/Submission.GrpcApi --no-build
# Terminal 3: gọi trực tiếp dịch vụ chấm và in lịch sử
dotnet run --project src/Submission.GrpcClient --no-build -- http://localhost:5101
```

Mở [requests.http](requests.http) để thử REST ở cổng 5000. Chạy ca 6 khi đã dừng dịch vụ chấm, sau đó mở lại dịch vụ. Thiếu `answerText` được kiểm tra ở API và trả 400 trước khi tạo message Protobuf.

## Năm câu hỏi thiết kế

1. **Ranh giới.** Người dùng gửi JSON vào `Submission.GrpcApi` ở cổng 5000. API gọi `Grading.GrpcService` ở cổng 5101, chờ điểm rồi trả JSON. Cổng 5101 dành cho dịch vụ nội bộ.
2. **Thủ tục.** `GradeSubmission` nhận một bài, trả một kết quả. `GetSubmissionHistory` nhận mã sinh viên, trả một danh sách kết quả. Cả hai là unary. Với CalcGrpc, `MultiplicationTable` dùng server streaming để gửi từng dòng sau một lần gọi.
3. **Hợp đồng.** Yêu cầu chấm gồm `submission_id: int32 = 1`, `assignment_id: int32 = 2`, `student_id: string = 3`, `answer_text: string = 4`. Phản hồi gồm `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`. Lịch sử nhận `student_id = 1`; kết quả trả lại mã sinh viên và danh sách `records = 2`. Số trường xác định cách giải mã, nên phải giữ nguyên sau khi dùng chung.
4. **Lỗi và thời gian.** API chặn dữ liệu thiếu và trả HTTP 400. Dịch vụ chấm trả `InvalidArgument` cho dữ liệu gRPC sai. API đặt deadline 3 giây, truyền `RequestAborted` để hủy khi máy khách ngắt, và trả 503 khi dịch vụ chấm không đáp ứng. Lịch sử lưu trong bộ nhớ, mất khi tắt dịch vụ chấm.
5. **Kết nối và sinh mã.** `GradingUrl` đặt trong cấu hình. Dịch vụ chấm dùng `GrpcServices="Server"` để sinh lớp cơ sở. API nộp bài và console dùng `"Client"` để sinh stub từ cùng tệp `grading.proto`. API tái sử dụng một `GrpcChannel` qua DI.

## Đo JSON và Protobuf

`Submission.GrpcClient` đo cùng trường dữ liệu bằng JSON UTF-8 và `CalculateSize()` của Protobuf. Mỗi thông điệp gRPC cộng 5 byte khung; phép đo chưa tính header HTTP/2. Protobuf dùng số trường thay cho tên trường nên phần nội dung gọn hơn. Phép đo byte không cho biết bên nào chạy nhanh hơn.

| Nội dung đo | JSON | Protobuf | Protobuf + khung gRPC |
|---|---:|---:|---:|
| Yêu cầu | 134 B | 74 B | 79 B |
| Phản hồi | 127 B | 79 B | 84 B |
| Tổng | 261 B | 153 B | 163 B |

Yêu cầu gRPC có cả khung nhỏ hơn JSON khoảng 41%.

## Kết quả chạy

- Hai solution build với 0 cảnh báo, 0 lỗi. CalcGrpc tính đúng bốn phép và nhận đủ 10 dòng bảng 7.
- Sáu ca trong `requests.http` lần lượt trả `200, 200, 200, 400, 400, 503`. Hai bài nộp hợp lệ được dịch vụ gRPC chấm 8 và 3 điểm.
- Console gọi thẳng cổng 5101 và chấm bài 2001 được 8 điểm. `GetSubmissionHistory("SV001")` đọc lại ba bản ghi 1001, 1002, 2001 với điểm 8, 3, 8.

## Phá thử EduSubmit

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt dịch vụ chấm, gửi một bài hợp lệ | 503, gRPC `Unavailable` | 503, gRPC `DeadlineExceeded` | Lời gọi không kết nối được trước deadline 3 giây. |
| Bỏ `answerText` trong JSON | 400 | 400, thông báo cần `answerText` | API kiểm tra dữ liệu trước lời gọi gRPC. |
| Gửi JSON bị cắt giữa chừng | 400 | 400 | ASP.NET Core không đọc được request body. |
| Truy cập cổng 5101 qua HTTP/1.1 | 400 | 400, “HTTP/2 only endpoint” | Dịch vụ chấm chỉ dùng HTTP/2. |

[Xem bảng phá thử CalcGrpc](CalcGrpc/README.md#bảng-phá-thử).
