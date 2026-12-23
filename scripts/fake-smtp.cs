#:include FakeSmtpServer.cs
#:property PublishAot=false

// A mail server on localhost:2525, which is where src/Cms sends its emails.
//
//   dotnet run scripts/fake-smtp.cs               accepts everything
//   dotnet run scripts/fake-smtp.cs -- temporary  refuses every recipient with a 451 (try again later)
//   dotnet run scripts/fake-smtp.cs -- permanent  refuses every recipient with a 550 (unknown address)
//
// Do not run it at all to try what happens while the mail server is down.

using Our.Umbraco.MailQueue.Testing;

string mode = args.FirstOrDefault() ?? "accept";
using var server = new FakeSmtpServer(2525);
server.OnRecipient = mode switch
{
    "temporary" => _ => "451 4.3.0 Try again later",
    "permanent" => _ => "550 5.1.1 No such user",
    _ => null,
};
server.OnData = data =>
{
    Console.WriteLine($"--- {DateTime.Now:T}\n{data}");
    return null;
};
server.Start();

Console.WriteLine($"Listening on localhost:{server.Port} ({mode}). Press Ctrl+C to stop.");
await Task.Delay(Timeout.Infinite);
