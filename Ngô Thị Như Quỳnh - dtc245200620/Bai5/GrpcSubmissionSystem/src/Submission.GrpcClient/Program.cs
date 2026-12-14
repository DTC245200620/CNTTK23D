using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var address = args.FirstOrDefault() ?? "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(address);
var client = new GradingService.GradingServiceClient(channel);
var request = new GradeSubmissionRequest
{
    SubmissionId = 2001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
};

try
{
    var reply = await client.GradeSubmissionAsync(request, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Bai {reply.SubmissionId}: {reply.Score} diem ({reply.Grader})");
    Console.WriteLine(reply.Feedback);

    var requestJson = JsonSerializer.SerializeToUtf8Bytes(new
    {
        submissionId = request.SubmissionId,
        assignmentId = request.AssignmentId,
        studentId = request.StudentId,
        answerText = request.AnswerText
    }).Length;
    var replyJson = JsonSerializer.SerializeToUtf8Bytes(new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    }).Length;
    var requestProto = request.CalculateSize();
    var replyProto = reply.CalculateSize();
    Console.WriteLine($"Yeu cau: JSON {requestJson} B | Protobuf {requestProto} B | gRPC {requestProto + 5} B");
    Console.WriteLine($"Phan hoi: JSON {replyJson} B | Protobuf {replyProto} B | gRPC {replyProto + 5} B");
    Console.WriteLine($"Tong: JSON {requestJson + replyJson} B | Protobuf {requestProto + replyProto} B | gRPC {requestProto + replyProto + 10} B");

    var history = await client.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = request.StudentId }, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Lich su {history.StudentId}: {history.Records.Count} bai");
    foreach (var record in history.Records)
        Console.WriteLine($"- Bai {record.SubmissionId}: {record.Score} diem, luc {record.GradedAt}");
    return 0;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
    return 1;
}
