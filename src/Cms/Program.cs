using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddWebsite()
    .AddComposers()
    .Build();

WebApplication app = builder.Build();


await app.BootUmbracoAsync();

app.UseHttpsRedirection();

// Something to fill the queue with: /dev/send?to=someone@example.com&subject=Hello&html=<b>Hi</b>
// Unauthenticated, so it exists on a developer's machine only.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/dev/send", async (IEmailSender sender, string? to, string? subject, string? html) =>
    {
        await sender.SendAsync(
            new EmailMessage(null, to ?? "visitor@example.com", subject ?? "Test email", html ?? "<p>Hello from the dev site.</p>", true),
            "Test",
            false,
            null);
        return Results.Text("Handed to IEmailSender.");
    });
}

app.UseUmbraco()
    .WithMiddleware(u =>
    {
        u.UseBackOffice();
        u.UseWebsite();
    })
    .WithEndpoints(u =>
    {
        u.UseBackOfficeEndpoints();
        u.UseWebsiteEndpoints();
    });

await app.RunAsync();
