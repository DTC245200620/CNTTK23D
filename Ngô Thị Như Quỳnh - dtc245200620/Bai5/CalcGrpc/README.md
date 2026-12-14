# Bài 5 – Phần 2: CalcGrpc

Ngô Thị Như Quỳnh – DTC245200620

## Cách chạy

Cần .NET 10 SDK. Mở terminal tại thư mục `CalcGrpc` và chạy:

```powershell
dotnet build CalcGrpc.slnx
dotnet run --project src/CalcGrpcService --no-build -- --urls http://localhost:5200
```

Mở terminal thứ hai trong cùng thư mục:

```powershell
dotnet run --project src/CalcGrpcClient --no-build -- http://localhost:5200
```

## Năm câu hỏi thiết kế

1. **Ai gọi ai?** Console client gọi trực tiếp dịch vụ tính toán nội bộ và chờ kết quả.
2. **Gọi thủ tục nào?** Hợp đồng có 5 RPC: `Add`, `Subtract`, `Multiply`, `Divide` là unary, còn `MultiplicationTable` trả một luồng.
3. **Dữ liệu gồm gì?** Bốn phép tính dùng `CalcRequest` có 2 trường `double`: `a = 1`, `b = 2`; `CalcReply` trả `result = 1`. Luồng bảng cửu chương nhận `number = 1`, `delay_ms = 2` và trả từng dòng gồm `step = 1`, `line = 2`. Protobuf dựa vào số trường, nên đổi số có thể làm hai bên hiểu sai dữ liệu.
4. **Xử lý lỗi thế nào?** Đầu vào sai trả `InvalidArgument`. Client đặt deadline và có thể hủy bằng token. Server dùng token của lời gọi để dừng phát luồng.
5. **Kết nối ở đâu?** Kestrel dùng HTTP/2 ở `localhost:5200`. Hai project dùng chung `calculator.proto`. `GrpcServices="Server"` sinh lớp cơ sở để cài đặt; `GrpcServices="Client"` sinh stub để gọi.

## Bảng phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Gửi HTTP/1.1 vào cổng 5200 | HTTP 400 | HTTP 400, “HTTP/2 only endpoint” | Cổng này chỉ nhận HTTP/2. |
| Tắt máy chủ rồi chạy client | `Unavailable` | `DeadlineExceeded` sau 3 giây | Client không kết nối được trước khi chạm deadline. |
| Gọi bảng cửu chương số 10 | `InvalidArgument` | `InvalidArgument`, “So phai tu 1 den 9.” | Dịch vụ chỉ nhận bảng 1 đến 9. |
| Gọi bảng 9 với deadline 700 ms, mỗi dòng cách nhau 200 ms | Nhận khoảng 4 dòng rồi `DeadlineExceeded` | Nhận 4 dòng rồi `DeadlineExceeded` | Máy chủ gửi dòng đầu ngay, nhưng luồng bị cắt khi hết hạn. |
| Gọi `Divide(10, 0)` | `InvalidArgument` | `InvalidArgument`, “Khong the chia cho 0.” | Máy chủ kiểm tra mẫu số trước khi chia. |

## Kết quả chạy

Build 0 cảnh báo, 0 lỗi. Trích kết quả từ hai tiến trình khi chạy trên máy:

```text
Client: Add(10, 20) = 30
Client: Subtract(10, 3) = 7
Client: Multiply(7, 8) = 56
Client: Divide(100, 4) = 25
Client: Add voi deadline qua khu -> Loi RPC: DeadlineExceeded
Client: Add bi huy -> Loi RPC: Cancelled
Server: [Server] da gui dong 1: 7 x 1 = 7
Server: [Server] da gui dong 10: 7 x 10 = 70
Client: Nhan dong 10: 7 x 10 = 70
Client: Tong so dong da nhan: 10
```

### Ảnh kết quả

Hai ảnh dưới được xuất từ log của lần chạy CalcGrpc trên máy.

**Server** lắng nghe cổng `5200` và gửi từng dòng bảng cửu chương.

![Log chạy của CalcGrpcService](images/calcgrpc-server.png)

**Client** in kết quả bốn phép tính, nhận đủ 10 dòng bảng 7 và nhận 4 dòng bảng 9 trước khi hết deadline.

![Log chạy của CalcGrpcClient](images/calcgrpc-client.png)

