using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.FirstOrDefault() ?? "http://localhost:5200";
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

try
{
    Console.WriteLine($"CalcGrpcService: {serverUrl}");
    var add = await client.AddAsync(new CalcRequest { A = 10, B = 20 }, deadline: InSeconds(3));
    Console.WriteLine($"Add(10, 20) = {add.Result}");
    var subtract = await client.SubtractAsync(new CalcRequest { A = 10, B = 3 }, deadline: InSeconds(3));
    Console.WriteLine($"Subtract(10, 3) = {subtract.Result}");
    var multiply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 }, deadline: InSeconds(3));
    Console.WriteLine($"Multiply(7, 8) = {multiply.Result}");
    var divide = await client.DivideAsync(new CalcRequest { A = 100, B = 4 }, deadline: InSeconds(3));
    Console.WriteLine($"Divide(100, 4) = {divide.Result}");

    await ShowRpcError("Divide(10, 0)", StatusCode.InvalidArgument, async () =>
    {
        await client.DivideAsync(new CalcRequest { A = 10, B = 0 }, deadline: InSeconds(3));
    });
    await ShowRpcError("Add voi deadline qua khu", StatusCode.DeadlineExceeded, async () =>
    {
        await client.AddAsync(new CalcRequest { A = 1, B = 2 }, deadline: InSeconds(-1));
    });

    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    await ShowRpcError("Add bi huy", StatusCode.Cancelled, async () =>
    {
        await client.AddAsync(new CalcRequest { A = 3, B = 4 },
            deadline: InSeconds(3), cancellationToken: cancelled.Token);
    });

    Console.WriteLine("\nServer streaming: bang cuu chuong 7");
    await PrintTable(7, InSeconds(5));

    Console.WriteLine("\nBang cuu chuong 9 voi deadline 700 ms");
    await ShowRpcError("Bang 9", StatusCode.DeadlineExceeded, () => PrintTable(9, InSeconds(0.7)));
    await ShowRpcError("Bang 10", StatusCode.InvalidArgument, () => PrintTable(10, InSeconds(3)));

    return 0;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
    return 1;
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

async Task PrintTable(int number, DateTime deadline)
{
    var count = 0;
    using var call = client.MultiplicationTable(new TableRequest { Number = number, DelayMs = 200 },
        deadline: deadline);
    try
    {
        await foreach (var row in call.ResponseStream.ReadAllAsync())
        {
            count++;
            Console.WriteLine($"Nhan dong {row.Step}: {row.Line}");
        }
    }
    finally
    {
        Console.WriteLine($"Tong so dong da nhan: {count}");
    }
}

static DateTime InSeconds(double seconds) => DateTime.UtcNow.AddSeconds(seconds);

static async Task ShowRpcError(string name, StatusCode expected, Func<Task> call)
{
    try
    {
        await call();
    }
    catch (RpcException ex) when (ex.StatusCode == expected)
    {
        Console.WriteLine($"{name} -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
        return;
    }

    throw new InvalidOperationException($"{name}: cho doi {expected}, nhung loi goi thanh cong.");
}
