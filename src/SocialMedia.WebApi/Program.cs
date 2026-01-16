using System.Text;
using EducationCenter.Core.RepositoryContracts;
using EducationCenterAPI.Repositories;
using SocialMedia.Application.ServiceContracts;
using SocialMedia.Application.Services;
using SocialMedia.Infrastructure.Auth;
using SocialMedia.Infrastructure.Database;
using SocialMedia.Infrastructure.Email;
using SocialMedia.Infrastructure.FileUploading;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SocialMedia.Application.Service;
using SocialMedia.WebApi.Middlewares;
using SocialMedia.WebApi.Hubs;
using Microsoft.OpenApi.Models;
using SocialMedia.WebApi.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Sinks.Elasticsearch;
using Serilog.Debugging;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddDatabase(builder.Configuration);
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("jwt"));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("email"));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IEmailProcessorQueue, EmailProcessorQueue>();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IFileUploader, ServerFileUploader>();
builder.Services.AddScoped<SupabaseFileUploader>();
builder.Services.AddScoped<IPostService, PostService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IReactService, ReactService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<Supabase.Client>(_ => new Supabase.Client(
    builder.Configuration["Supabase:Url"],
    builder.Configuration["Supabase:Key"],
     new()
     {
         AutoRefreshToken = true,
         AutoConnectRealtime = true,
     })
);



SelfLog.Enable(Console.Error);

builder.Host.UseSerilog((context, lc) =>
{
    var uri = context.Configuration["ElasticConfiguration:Uri"]!;
    var user = context.Configuration["ElasticConfiguration:Username"]!;
    var pass = context.Configuration["ElasticConfiguration:Password"]!;

    lc
      .MinimumLevel.Information()
      .Enrich.FromLogContext()
      .Enrich.WithMachineName()
      .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
      .WriteTo.Console()
      .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(
    new Uri(context.Configuration["ElasticConfiguration:Uri"]!))
      {
          AutoRegisterTemplate = true,

          // ✅ أهم سطر لحل _type مع ES8
          TypeName = null,

          IndexFormat = $"myapp-{context.HostingEnvironment.EnvironmentName.ToLower()}-{DateTime.UtcNow:yyyy-MM}",

          ModifyConnectionSettings = c => c
              .BasicAuthentication(
                  context.Configuration["ElasticConfiguration:Username"]!,
                  context.Configuration["ElasticConfiguration:Password"]!)
              .ServerCertificateValidationCallback((o, cert, chain, errors) => true),

          EmitEventFailure = EmitEventFailureHandling.WriteToSelfLog
                       | EmitEventFailureHandling.RaiseCallback,
      });
});



var jwtOptions = builder.Configuration.GetSection("jwt").Get<JwtOptions>();

builder.Services.AddAuthentication().AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
{
   // if (jwtOptions is null) throw new Exception("jwt options is null");
    // save the authentication token to authentication properties so it can be accessed from httpContext object
    options.SaveToken = true;
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters()
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("ABCsh00l@UDEMYUPSKILL!devsAHMEDbaseErr933")),
        ValidateLifetime = false,
        ClockSkew = TimeSpan.Zero,
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                // If the request is for SignalR hub
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
    };
});
Serilog.Debugging.SelfLog.Enable(Console.Error);
builder.Services.AddCors(builder =>
{
    builder.AddDefaultPolicy(policyBuilder =>
    {
        policyBuilder
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

 builder.Services.AddHostedService<EmailProcessorService>();

builder.Services.AddDbContext<AppDbContext>(option => option
                .UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });

    // Add operation filter to apply security only to endpoints with [Authorize] attribute
    c.OperationFilter<AuthorizeCheckOperationFilter>();
    c.AddSignalRSwaggerGen();
});




var app = builder.Build();

app.UseGlobalErrorHandling();
using (var scope = app.Services.CreateScope())
{
    try
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (dbContext.Database.GetPendingMigrations().Any())
        {
            dbContext.Database.Migrate();
        }
    }
    catch (Exception) { }
}
app.UseStaticFiles();
app.UseCors();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SocialMediaAPI v1"));
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");
app.Run();
