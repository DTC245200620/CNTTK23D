using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var lastSubmissionId = 1000;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async Task<IResult> (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext context) =>
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { message = "Can assignmentId > 0, studentId va answerText." });
    }

    var submission = new GradeSubmissionRequest
    {
        SubmissionId = Interlocked.Increment(ref lastSubmissionId),
        AssignmentId = request.AssignmentId,
        StudentId = request.StudentId.Trim(),
        AnswerText = request.AnswerText
    };

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(submission,
            deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: context.RequestAborted);
        return Results.Ok(new SubmissionResult(reply.SubmissionId, reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);
