using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();
builder.Services.AddSingleton<ConcurrentDictionary<string, ConcurrentQueue<GradeRecord>>>();

var app = builder.Build();
app.MapGrpcService<GradingRpc>();
app.Run();

sealed class GradingRpc(
    ConcurrentDictionary<string, ConcurrentQueue<GradeRecord>> history,
    ILogger<GradingRpc> logger) : GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request, ServerCallContext context)
    {
        if (request.SubmissionId <= 0 || request.AssignmentId <= 0 ||
            string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Du lieu nop bai khong hop le."));
        }

        var studentId = request.StudentId.Trim();
        var score = request.AnswerText.Trim().Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };
        var feedback = score >= 8
            ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
            : "Bai nop can bo sung lap luan va vi du cu the hon.";

        history.GetOrAdd(studentId, _ => new ConcurrentQueue<GradeRecord>()).Enqueue(new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = studentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTimeOffset.UtcNow.ToString("O")
        });

        logger.LogInformation("[Grading] cham bai {Id} cua {Student}: {Score} diem",
            request.SubmissionId, studentId, score);

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));

        var studentId = request.StudentId.Trim();
        var reply = new HistoryReply { StudentId = studentId };
        if (history.TryGetValue(studentId, out var records))
            reply.Records.AddRange(records.ToArray());

        return Task.FromResult(reply);
    }
}
