using BossRushRelay;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<RelayService>();
var app = builder.Build();
app.UseWebSockets();
app.MapGet("/health", () => Results.Text("ok"));
app.MapGet("/ws", (HttpContext context, RelayService relay) => relay.HandleAsync(context));
app.Run();
