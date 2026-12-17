using Al_Boomeh.Api.Middleware;
using Al_Boomeh.Authorization;
using Al_Boomeh.Hubs;
using Al_Boomeh.Services;
using Al_BoomehAPI.BackgroundServices;
using Al_BoomehAPI.Middleware;
using Al_BoomehDAL.Classes;
using Al_BoomehDAL.Data;
using Al_BoomehDAL.Interfaces;
using Al_BoomehDAL.Models;
using Al_BoomehDAL.Seeding;
using Al_BoomehServices;
using Al_BoomehServices.Consumers;
using Al_BoomehServices.FirebasePusher;
using Al_BoomehServices.Interfaces;
using Al_BoomehServices.Jobs;
using Al_BoomehServices.Publishers;
using Al_BoomehServices.Services;
using Al_BoomehServices.Validators;
using FirebaseAdmin;
using FirebaseAdmin;
using FluentValidation;
using FluentValidation.AspNetCore;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Impl;
using Serilog;
using System;
using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using static Al_Boomeh.Controllers.OrdersController;


var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        path: "Logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14)
    .CreateLogger();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,


            ValidateAudience = true,


            ValidateLifetime = true,


            ValidateIssuerSigningKey = true,


            ValidIssuer = "Al-BoomehAPI",


            ValidAudience = "Al-BoomehAPIUsers",


            
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
        options.Events = new JwtBearerEvents
        { OnMessageReceived = context => 
        {
            if (context.Request.Path.StartsWithSegments("/hangfire") 
            && context.Request.Cookies.TryGetValue("hangfire_token", out var token)) { context.Token = token; } 

            var accessToken = context.Request.Query["access_token"];
            var isHubRequest = context.HttpContext.Request.Path.StartsWithSegments("/hubs");

            if (isHubRequest && !string.IsNullOrEmpty(accessToken))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
        };
       
    });
builder.Services.AddScoped<IAuthorizationHandler, StoreOwnerOrAdminHandler>();
builder.Services.AddScoped<IAuthorizationHandler, CustomerOwnerOrAdminHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("StoreOwnerOrAdmin", policy =>
        policy.Requirements.Add(new StoreOwnerOrAdminRequirement()));
    options.AddPolicy("CustomerOwnerOrAdmin", policy =>
        policy.Requirements.Add(new CustomerOwnerOrAdminRequirement()));
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("AuthLimiter", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

builder.Services.AddSwaggerGen(options =>
{
   
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",


        Type = SecuritySchemeType.Http,


       
        Scheme = "Bearer",


        BearerFormat = "JWT",


        In = ParameterLocation.Header,


        Description = "Enter: Bearer {your JWT token}"
    });


   
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },


            
            new string[] {}
        }
    });
});


builder.Host.UseSerilog();
var uri = builder.Configuration["RabbitMq:Uri"]
          ?? throw new InvalidOperationException("RabbitMq:Uri is missing");

var factory = new ConnectionFactory
{
    Uri = new Uri(uri),
    ClientProvidedName = "al-boomeh"
};
builder.Services.AddHostedService<PushOrderStatus>();

IConnection connection = await factory.CreateConnectionAsync();

builder.Services.AddSingleton(connection);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditScope, AuditScope>();
builder.Services.AddValidatorsFromAssemblyContaining<AppValidators>();
builder.Services.AddScoped<AuditingSaveChangesInterceptor>();
builder.Services.AddScoped<ISmsSender, SmsSender>();
builder.Services.AddScoped<ISendOTP,OtpService>();
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddScoped<ICurrentUser, CurrentUserService>();
builder.Services.AddHostedService<OrdersCountBackService>();


builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
    options.AddInterceptors(sp.GetRequiredService<AuditingSaveChangesInterceptor>());

    if (builder.Environment.IsDevelopment())
    {
        options.LogTo(Console.WriteLine, LogLevel.Information)
               .EnableSensitiveDataLogging();
    }
});

builder.Services.AddHangfire(config =>
{
    config.UseSqlServerStorage(
        builder.Configuration.GetConnectionString("DefaultConnection"));
});

builder.Services.AddHangfireServer();

builder.Services.AddScoped<IDevicesService, DevicesService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDeclineAbandonedOrders, OrderService>();
builder.Services.AddScoped<IDailyReports, StoreService>();
builder.Services.AddScoped<ISendDailyReports, StoreService>();
builder.Services.AddScoped<IAnalyticsService,AnalyticService>();
builder.Services.AddScoped<ICreateDailyReport, StoreService>();
builder.Services.AddScoped<ITokenCleanup, RefreshTokenService>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IDriverService, DriversService>();
builder.Services.AddScoped<IProductOptionService, ProductOptionService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IStoreService, StoreService>();
builder.Services.AddScoped<IVoucherService, VoucherService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddSingleton<IOrderPlaced, OrderPlaced>();
builder.Services.AddSingleton<IOrderStatusChanged, OrderStatusChanged>();
builder.Services.AddSingleton<ISendOrderConfirmation,SendOrderConfirmation>();
builder.Services.AddHostedService<NotificationsOrderPlaced>();
builder.Services.AddHostedService<SavingAnalytics>();
builder.Services.AddHostedService<ConfirmationWorker>();
builder.Services.AddHostedService<OutBoxRelay>();
builder.Services.AddHostedService<OrderPushConsumer>();
builder.Services.AddScoped<INotificationEngine, NotificationEngine>();
builder.Services.AddScoped<IProcessedMessageService, ProcessedMessageService>();
builder.Services.AddScoped<IOutBoxMessageService, OutBoxMessageService>();
builder.Services.AddScoped<IOutBoxMessagesCleanUp, OutBoxMessageService>();
builder.Services.AddScoped<IPushSender, FirebasePushSender>();
builder.Services.AddScoped<IUserConnectionService, UserConnectionService>();
builder.Services.AddScoped<IConnectionStore, UserConnectionService>();
builder.Services.AddScoped<ISocketSender, SignalRSocketSender>();
builder.Services.AddHostedService<ConnectionHeartbeat>();
builder.Services.AddSignalR();

var serviceAccountPath = builder.Configuration["Firebase:ServiceAccountPath"]
    ?? throw new InvalidOperationException("Firebase:ServiceAccountPath is missing");

var serviceAccount = CredentialFactory.FromFile<ServiceAccountCredential>(serviceAccountPath);

FirebaseApp.Create(new AppOptions
{
    Credential = serviceAccount.ToGoogleCredential()
});

var copyName = builder.Configuration["urls"] ?? "default";
builder.Services.AddSingleton(new AppCopy(copyName));


var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var appCopy = scope.ServiceProvider.GetRequiredService<AppCopy>();

    await context.UserConnections
        .Where(c => c.CopyName == appCopy.Name)
        .ExecuteDeleteAsync();
}


app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();


app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthorizationFilter() }
});

var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
recurringJobs.RemoveIfExists("cancel-abandoned-orders");
recurringJobs.AddOrUpdate<IDeclineAbandonedOrders>( "decline-abandoned-orders", x => x.DeclineAbandonedOrders(),"*/5 * * * *");

app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<ITokenCleanup>("token-cleanup", x => x.TokenCleanup(), "0 3 * * *");

app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<IOutBoxMessagesCleanUp>("out-box-messages-cleanup", x => x.OutBoxMessagesCleanUp(), "0 4 * * *");


app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<IDailyReports>("daily-report", x => x.DailyReports(), "0 2 * * *");


app.Lifetime.ApplicationStopping.Register(() =>
{
    connection.CloseAsync().GetAwaiter().GetResult();
});

app.UseWebSockets();

app.Map("/ws/echo", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    var buffer = new byte[4096];

    var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

    while (!received.CloseStatus.HasValue)
    {
        var message = new ArraySegment<byte>(buffer, 0, received.Count);
        await socket.SendAsync(message, received.MessageType, received.EndOfMessage, CancellationToken.None);

        received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
    }

    await socket.CloseAsync(received.CloseStatus.Value, received.CloseStatusDescription, CancellationToken.None);
});


app.MapControllers();

app.MapHub<OrdersHub>("/hubs/orders");

try
{
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}