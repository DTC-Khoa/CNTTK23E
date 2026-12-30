using BookTransfer;
using Grpc.Core;
using Grpc.Net.Client;

string title;
string quantityText;

if (args.Length >= 2)
{
    title = args[0];
    quantityText = args[1];
}
else
{
    Console.Write("Tên sách: ");
    title = Console.ReadLine() ?? string.Empty;
    Console.Write("Số bản sách: ");
    quantityText = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(quantityText, out var quantity))
{
    Console.Error.WriteLine("Số bản sách phải là một số nguyên.");
    return 1;
}

var address = Environment.GetEnvironmentVariable("GRPC_ADDRESS") ?? "http://localhost:5001";
using var channel = GrpcChannel.ForAddress(address);
var client = new TransferService.TransferServiceClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest { BookTitle = title, Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Đã gửi phiếu chuyển sách. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Yêu cầu đã hết thời hạn 3 giây khi gọi dịch vụ chuyển sách.");
    return 1;
}
catch (RpcException exception)
{
    Console.Error.WriteLine($"Gọi gRPC thất bại ({exception.StatusCode}): {exception.Status.Detail}");
    return 1;
}
