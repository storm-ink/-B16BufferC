using B16BufferC.App;
using B16BufferC.App.Hubs;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBufferC(builder.Configuration);

var app = builder.Build();
app.MapHub<BufferCHub>("/bufferhub");
app.MapGet("/", () => "Buffer C Service Running");
app.Run();
