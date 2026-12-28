using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Goals;
using Partner.Application.Accounts;
using Partner.Application.Focus;
using Partner.Application.Challenges;
using Partner.Application.Activities;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Accounts;
using Partner.Infrastructure.Goals;
using Partner.Infrastructure.Focus;
using Partner.Infrastructure.Challenges;
using Partner.Infrastructure.Activities;
using Partner.Infrastructure.Persistence;
using Partner.Api.Focus;
using Partner.Api.Identity;
using Partner.Api.Accounts;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var rawConnectionString = builder.Configuration.GetConnectionString("Partner")
    ?? throw new InvalidOperationException("ConnectionStrings:Partner is required.");
var connectionString = NormalizePostgresConnectionString(rawConnectionString);
var emailDisabled = builder.Configuration.GetValue("Email:Disabled", false);
var trustForwardedHeaders = builder.Configuration.GetValue("Proxy:TrustForwardedHeaders", false);

if (builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddConsole();
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
}

builder.Services.AddDbContext<PartnerDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "Partner.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddIdentityApiEndpoints<IdentityUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.SignIn.RequireConfirmedEmail = !builder.Environment.IsDevelopment() && !emailDisabled;
    })
    .AddEntityFrameworkStores<PartnerDbContext>();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<DevelopmentRecoveryMailbox>();
    builder.Services.AddSingleton<IEmailSender<IdentityUser>, DevelopmentIdentityEmailSender>();
    var keyDirectory = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", ".local", "data-protection-dev"));
    Directory.CreateDirectory(keyDirectory);
    builder.Services.AddDataProtection()
        .SetApplicationName("Partner")
        .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
}
else
{
    var allowedHosts = builder.Configuration["AllowedHosts"]?
        .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
    if (allowedHosts.Length == 0 || allowedHosts.Contains("*", StringComparer.Ordinal))
        throw new InvalidOperationException("AllowedHosts must list the public application hostnames outside Development.");
    if (emailDisabled)
    {
        builder.Services.AddSingleton<IEmailSender<IdentityUser>, DisabledIdentityEmailSender>();
    }
    else
    {
        var smtpOptions = builder.Configuration.GetSection("Email:Smtp").Get<SmtpEmailOptions>() ?? new SmtpEmailOptions();
        smtpOptions.Validate();
        builder.Services.AddSingleton(smtpOptions);
        builder.Services.AddSingleton<IEmailSender<IdentityUser>, SmtpIdentityEmailSender>();
    }
}
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Partner.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
var identityRateLimit = builder.Configuration.GetSection("Security:IdentityRateLimit");
var identityPermitLimit = identityRateLimit.GetValue("PermitLimit", 30);
var identityWindowSeconds = identityRateLimit.GetValue("WindowSeconds", 60);
if (identityPermitLimit < 1 || identityWindowSeconds < 1)
    throw new InvalidOperationException("Security:IdentityRateLimit values must be positive.");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/problem+json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many account requests. Try again shortly."
            }, cancellationToken);
    };
    options.AddPolicy(IdentityRateLimitPolicy.PolicyName, context =>
        IdentityRateLimitPolicy.GetPartition(context, identityPermitLimit, TimeSpan.FromSeconds(identityWindowSeconds)));
});
builder.Services.AddAuthorization();
builder.Services.AddSignalR();
builder.Services.AddHostedService<FocusRoomOutboxDispatcher>();
builder.Services.AddHostedService<FocusRoomRetentionService>();
builder.Services.AddScoped<IGoalService, EfGoalService>();
builder.Services.AddScoped<IProfileService, EfProfileService>();
builder.Services.AddScoped<IGoalReminderService, EfGoalReminderService>();
builder.Services.AddScoped<IProductAnalytics, EfProductAnalytics>();
builder.Services.AddScoped<IUserBlockService, EfUserBlockService>();
var matchWeights = builder.Configuration.GetSection("Matching:Weights").Get<MatchScoreWeights>() ?? new MatchScoreWeights();
if (!matchWeights.IsValid()) throw new InvalidOperationException("Invalid matching weights.");
builder.Services.AddSingleton(matchWeights);
builder.Services.AddScoped<IConnectService, EfConnectService>();
builder.Services.AddScoped<IFocusRoomService, EfFocusRoomService>();
builder.Services.AddScoped<IFocusRoomChatService, EfFocusRoomChatService>();
builder.Services.AddScoped<IFocusRoomSafetyService, EfFocusRoomSafetyService>();
builder.Services.AddScoped<IFocusTimerService, EfFocusTimerService>();
builder.Services.AddScoped<IChallengeService, EfChallengeService>();
builder.Services.AddScoped<IActivityService, EfActivityService>();
builder.Services.AddScoped<AccountDataExportService>();
builder.Services.AddScoped<AccountDeletionService>();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

var app = builder.Build();
if (builder.Configuration.GetValue("Database:AutoMigrate", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<PartnerDbContext>().Database.MigrateAsync();
}
if (trustForwardedHeaders)
{
    var forwardedHeadersOptions = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    };
    forwardedHeadersOptions.KnownIPNetworks.Clear();
    forwardedHeadersOptions.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedHeadersOptions);
}
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    var (status, title) = exception switch
    {
        ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
        KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        InvalidOperationException => (StatusCodes.Status409Conflict, "The requested action is no longer available."),
        UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "This action is not allowed."),
        _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
    };
    context.Response.StatusCode = status;
    await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = title });
}));

if (app.Environment.IsDevelopment()) app.MapOpenApi();
if (!trustForwardedHeaders) app.UseHttpsRedirection();
var webIndexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
var serveSpa = File.Exists(webIndexPath);
if (serveSpa)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (context.User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId))
    {
        var deletion = context.RequestServices.GetRequiredService<AccountDeletionService>();
        if (await deletion.IsDeletedAsync(userId, context.RequestAborted))
        {
            await context.SignOutAsync();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "This account has been deleted."
            }, context.RequestAborted);
            return;
        }
    }
    await next();
});
app.Use(async (context, next) =>
{
    var isMutation = HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method)
        || HttpMethods.IsPatch(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method);
    if (isMutation && context.Request.Path.StartsWithSegments("/api") && context.Request.Cookies.ContainsKey("Partner.Auth"))
    {
        try
        {
            await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException exception)
        {
            context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Partner.Antiforgery")
                .LogWarning(exception, "Antiforgery validation failed for {Method} {Path}; token header present: {HeaderPresent}.", context.Request.Method, context.Request.Path, context.Request.Headers.ContainsKey("X-CSRF-TOKEN"));
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 400, Title = "Antiforgery token is missing or invalid." });
            return;
        }
    }
    await next();
});
app.UseAuthorization();
var identity = app.MapGroup("/api/auth");
identity.RequireRateLimiting(IdentityRateLimitPolicy.PolicyName);
identity.MapIdentityApi<IdentityUser>();
identity.MapPost("/logout", async (SignInManager<IdentityUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.Ok();
}).RequireAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapPost("/api/dev/recovery/request", async ([FromBody] DevelopmentRecoveryRequest request, HttpContext context, UserManager<IdentityUser> users, DevelopmentRecoveryMailbox mailbox) =>
    {
        if (!IsLocalDevelopmentRequest(context)) return Results.NotFound();
        var user = await users.FindByEmailAsync(request.Email);
        if (user is not null)
        {
            var rawCode = await users.GeneratePasswordResetTokenAsync(user);
            mailbox.Put(request.Email, WebEncoders.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(rawCode)));
        }
        return Results.Ok();
    }).RequireRateLimiting(IdentityRateLimitPolicy.PolicyName);
    app.MapPost("/api/dev/recovery/reset", async ([FromBody] DevelopmentResetPasswordRequest request, HttpContext context, UserManager<IdentityUser> users) =>
    {
        if (!IsLocalDevelopmentRequest(context)) return Results.NotFound();
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["InvalidToken"] = ["The reset code is invalid or expired."] });
        string rawCode;
        try { rawCode = System.Text.Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.ResetCode)); }
        catch (FormatException) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["InvalidToken"] = ["The reset code is invalid or expired."] }); }
        var result = await users.ResetPasswordAsync(user, rawCode, request.NewPassword);
        return result.Succeeded
            ? Results.Ok()
            : Results.ValidationProblem(result.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(error => error.Description).ToArray()));
    }).RequireRateLimiting(IdentityRateLimitPolicy.PolicyName);
    app.MapGet("/api/dev/recovery-mailbox", (string email, HttpContext context, DevelopmentRecoveryMailbox mailbox) =>
    {
        if (!IsLocalDevelopmentRequest(context))
            return Results.NotFound();
        return mailbox.TryTake(email, out var code) ? Results.Ok(new { code }) : Results.NotFound();
    }).RequireRateLimiting(IdentityRateLimitPolicy.PolicyName);
}
app.MapGet("/api/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
{
    var tokens = antiforgery.GetAndStoreTokens(context);
    return Results.Ok(new { requestToken = tokens.RequestToken });
});
var me = app.MapGroup("/api/v1/me").RequireAuthorization();
me.MapGet("/product-analytics", async (HttpContext context, IProductAnalytics analytics, CancellationToken ct) =>
    Results.Ok(new { enabled = await analytics.GetEnabledAsync(UserId(context), ct) }));
me.MapPut("/product-analytics", async (UpdateProductAnalyticsCommand command, HttpContext context, IProductAnalytics analytics, CancellationToken ct) =>
{
    await analytics.SetEnabledAsync(UserId(context), command.Locale, command.Enabled, ct);
    return Results.Ok(new { enabled = command.Enabled });
});
me.MapPost("/focus-value-feedback", async (FocusValueFeedbackCommand command, HttpContext context, IProductAnalytics analytics, CancellationToken ct) =>
{
    ProductEvent? kind = command.Value switch
    {
        "helpful" => ProductEvent.FocusValueHelpful,
        "neutral" => ProductEvent.FocusValueNeutral,
        "notHelpful" => ProductEvent.FocusValueNotHelpful,
        _ => null
    };
    if (kind is null) return Results.BadRequest();
    var userId = UserId(context);
    if (!await analytics.GetEnabledAsync(userId, ct)) return Results.Conflict();
    await analytics.TrackAsync(userId, kind.Value, ct);
    return Results.NoContent();
});
me.MapGet("", async (HttpContext context, UserManager<IdentityUser> users) =>
{
    var user = await users.FindByIdAsync(UserId(context));
    return user is null ? Results.NotFound() : Results.Ok(new { userId = user.Id, email = user.Email });
});
me.MapGet("/profile", async (HttpContext context, IProfileService profiles, CancellationToken ct) =>
    Results.Ok(await profiles.GetProfileAsync(UserId(context), ct)));
me.MapPut("/profile", async (UpdateProfileCommand command, HttpContext context, IProfileService profiles, CancellationToken ct) =>
    Results.Ok(await profiles.UpdateProfileAsync(UserId(context), command, ct)));
me.MapGet("/preferences", async (HttpContext context, IProfileService profiles, CancellationToken ct) =>
    Results.Ok(await profiles.GetPreferencesAsync(UserId(context), PreferredLocale(context), ct)));
me.MapPut("/preferences", async (UpdatePreferencesCommand command, HttpContext context, IProfileService profiles, CancellationToken ct) =>
    Results.Ok(await profiles.UpdatePreferencesAsync(UserId(context), command, ct)));
me.MapGet("/goal-reminders", async (string? timezone, HttpContext context, IGoalReminderService reminders, CancellationToken ct) =>
    Results.Ok(await reminders.GetAsync(UserId(context), timezone, ct)));
me.MapPut("/goal-reminders", async (UpdateGoalReminderCommand command, HttpContext context, IGoalReminderService reminders, CancellationToken ct) =>
    Results.Ok(await reminders.UpdateAsync(UserId(context), command, ct)));
me.MapPost("/goal-reminders/dismiss", async (HttpContext context, IGoalReminderService reminders, CancellationToken ct) =>
    Results.Ok(await reminders.DismissAsync(UserId(context), ct)));
me.MapGet("/export", async (HttpContext context, UserManager<IdentityUser> users, AccountDataExportService exports, CancellationToken ct) =>
{
    var userId = UserId(context);
    var user = await users.FindByIdAsync(userId);
    if (user is null) return Results.NotFound();
    var bytes = await exports.CreateAsync(userId, user.Email, user.EmailConfirmed, ct);
    return Results.File(bytes, "application/json", "partner-data-export.json");
});
me.MapDelete("", async ([FromBody] DeleteAccountCommand command, HttpContext context, UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signInManager, AccountDeletionService deletionService, CancellationToken ct) =>
{
    var user = await users.FindByIdAsync(UserId(context));
    if (user is null) return Results.NotFound();
    var confirmed = !string.IsNullOrWhiteSpace(command.ConfirmEmail)
        && string.Equals(command.ConfirmEmail.Trim(), user.Email, StringComparison.OrdinalIgnoreCase);
    var passwordValid = !string.IsNullOrWhiteSpace(command.Password)
        && (await signInManager.CheckPasswordSignInAsync(user, command.Password, lockoutOnFailure: true)).Succeeded;
    if (!confirmed || !passwordValid)
        return Results.BadRequest(new ProblemDetails { Status = 400, Title = "The password or email confirmation is incorrect." });
    await deletionService.DeleteAsync(user, ct);
    await signInManager.SignOutAsync();
    return Results.NoContent();
});
app.MapHealthChecks("/health/live");
app.MapGet("/health/ready", async (PartnerDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.MapGet("/api/v1/me/blocks", async (HttpContext context, IUserBlockService service, CancellationToken ct) =>
    Results.Ok(await service.ListAsync(UserId(context), ct))).RequireAuthorization();
app.MapPost("/api/v1/users/{targetUserId}/block", async (string targetUserId, HttpContext context, IUserBlockService service, CancellationToken ct) =>
{
    await service.BlockAsync(UserId(context), targetUserId, ct);
    return Results.NoContent();
}).RequireAuthorization();
app.MapDelete("/api/v1/users/{targetUserId}/block", async (string targetUserId, HttpContext context, IUserBlockService service, CancellationToken ct) =>
{
    await service.UnblockAsync(UserId(context), targetUserId, ct);
    return Results.NoContent();
}).RequireAuthorization();

var connect = app.MapGroup("/api/v1/connect").RequireAuthorization();
connect.MapGet("/discover", async (string? category, string? language, string? search, bool? byName,
    HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.DiscoverAsync(UserId(context), ct, category, language, search, byName ?? false)));
connect.MapGet("/preferences", async (HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.GetMatchPreferenceAsync(UserId(context), ct)));
connect.MapPut("/preferences", async ([FromBody] UpdateMatchPreferenceCommand command, HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.UpdateMatchPreferenceAsync(UserId(context), command, ct)));
connect.MapGet("/requests", async (HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.ListRequestsAsync(UserId(context), ct)));
connect.MapPost("/requests", async ([FromBody] SendWorkRequestCommand command, HttpContext context, IConnectService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var request = await service.SendRequestAsync(UserId(context), command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.ConnectionRequested, ct);
    return Results.Created($"/api/v1/connect/requests/{request.Id}", request);
});
connect.MapPost("/requests/{requestId:guid}/accept", async (Guid requestId, HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.AcceptRequestAsync(UserId(context), requestId, ct)));
connect.MapPost("/requests/{requestId:guid}/decline", async (Guid requestId, HttpContext context, IConnectService service, CancellationToken ct) =>
{
    await service.DeclineRequestAsync(UserId(context), requestId, ct);
    return Results.NoContent();
});
connect.MapPost("/requests/{requestId:guid}/withdraw", async (Guid requestId, HttpContext context, IConnectService service, CancellationToken ct) =>
{
    await service.WithdrawRequestAsync(UserId(context), requestId, ct);
    return Results.NoContent();
});
connect.MapGet("/connections", async (HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.ListConnectionsAsync(UserId(context), ct)));
connect.MapDelete("/connections/{connectionId:guid}", async (Guid connectionId, HttpContext context, IConnectService service, CancellationToken ct) =>
{
    await service.EndConnectionAsync(UserId(context), connectionId, ct);
    return Results.NoContent();
});
connect.MapGet("/conversations/{conversationId:guid}/messages", async (Guid conversationId, long? beforeId, int? take, HttpContext context, IConnectService service, CancellationToken ct) =>
    Results.Ok(await service.ListMessagesAsync(UserId(context), conversationId, beforeId, take ?? 50, ct)));
connect.MapPost("/conversations/{conversationId:guid}/messages", async (Guid conversationId, [FromBody] SendDirectMessageCommand command, HttpContext context, IConnectService service, CancellationToken ct) =>
{
    var item = await service.SendMessageAsync(UserId(context), conversationId, command, ct);
    return Results.Created($"/api/v1/connect/conversations/{conversationId}/messages/{item.Id}", item);
});

var focusRooms = app.MapGroup("/api/v1/focus/rooms").RequireAuthorization();
app.MapHub<FocusRoomHub>("/hubs/focus").RequireAuthorization();
focusRooms.MapGet("", async (HttpContext context, IFocusRoomService service, CancellationToken ct) =>
    Results.Ok(await service.ListOpenAsync(UserId(context), ct)));
focusRooms.MapPost("", async ([FromBody] CreateFocusRoomCommand command, HttpContext context, IFocusRoomService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var room = await service.CreateAsync(UserId(context), command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.FocusRoomCreated, ct);
    return Results.Created($"/api/v1/focus/rooms/{room.Id}", room);
});
focusRooms.MapPost("/{roomId:guid}/join", async (Guid roomId, HttpContext context, IFocusRoomService service, CancellationToken ct) =>
    Results.Ok(await service.JoinAsync(UserId(context), roomId, ct)));
focusRooms.MapPost("/{roomId:guid}/heartbeat", async (Guid roomId, HttpContext context, IFocusRoomService service, CancellationToken ct) =>
{
    await service.HeartbeatAsync(UserId(context), roomId, ct);
    return Results.NoContent();
});
focusRooms.MapPost("/{roomId:guid}/leave", async (Guid roomId, HttpContext context, IFocusRoomService service, CancellationToken ct) =>
{
    await service.LeaveAsync(UserId(context), roomId, ct);
    return Results.NoContent();
});
focusRooms.MapPost("/{roomId:guid}/close", async (Guid roomId, HttpContext context, IFocusRoomService service, CancellationToken ct) =>
{
    await service.CloseAsync(UserId(context), roomId, ct);
    return Results.NoContent();
});
focusRooms.MapGet("/{roomId:guid}/participants", async (Guid roomId, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
    Results.Ok(await service.ListParticipantsAsync(UserId(context), roomId, ct)));
focusRooms.MapGet("/{roomId:guid}/messages", async (Guid roomId, long? afterId, long? beforeId, int? take, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
    Results.Ok(await service.ListMessagesAsync(UserId(context), roomId, afterId, beforeId, take ?? 50, ct)));
focusRooms.MapGet("/{roomId:guid}/mute", async (Guid roomId, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
    Results.Ok(await service.GetMuteAsync(UserId(context), roomId, ct)));
focusRooms.MapPut("/{roomId:guid}/mute", async (Guid roomId, [FromBody] SetFocusRoomMuteCommand command, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
    Results.Ok(await service.SetMuteAsync(UserId(context), roomId, command.Muted, ct)));
focusRooms.MapPost("/{roomId:guid}/messages", async (Guid roomId, [FromBody] SendFocusRoomMessageCommand command, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
{
    var message = await service.SendMessageAsync(UserId(context), roomId, command, ct);
    return Results.Created($"/api/v1/focus/rooms/{roomId}/messages/{message.Id}", message);
});
focusRooms.MapPost("/{roomId:guid}/emotes", async (Guid roomId, [FromBody] SendFocusRoomEmoteCommand command, HttpContext context, IFocusRoomChatService service, CancellationToken ct) =>
{
    var message = await service.SendEmoteAsync(UserId(context), roomId, command, ct);
    return Results.Created($"/api/v1/focus/rooms/{roomId}/messages/{message.Id}", message);
});
focusRooms.MapPost("/{roomId:guid}/reports", async (Guid roomId, [FromBody] CreateFocusRoomReportCommand command, HttpContext context, IFocusRoomSafetyService service, CancellationToken ct) =>
{
    var reportId = await service.ReportAsync(UserId(context), roomId, command, ct);
    return Results.Created($"/api/v1/focus/rooms/{roomId}/reports/{reportId}", new { id = reportId });
});
focusRooms.MapGet("/{roomId:guid}/reports", async (Guid roomId, HttpContext context, IFocusRoomSafetyService service, CancellationToken ct) =>
    Results.Ok(await service.ListReportsForOwnerAsync(UserId(context), roomId, ct)));
focusRooms.MapPost("/{roomId:guid}/reports/{reportId:guid}/review", async (Guid roomId, Guid reportId, [FromBody] ReviewFocusRoomReportCommand command, HttpContext context, IFocusRoomSafetyService service, IHubContext<FocusRoomHub> hub, CancellationToken ct) =>
{
    var result = await service.ReviewReportAsync(UserId(context), roomId, reportId, command, ct);
    if (result.RemovedUserId is not null)
        await hub.Clients.User(result.RemovedUserId).SendAsync("ParticipantRemoved", roomId, ct);
    return Results.Ok(new { result.SessionId, result.RemovedUserId });
});
focusRooms.MapGet("/{roomId:guid}/timer", async (Guid roomId, HttpContext context, IFocusTimerService service, CancellationToken ct) =>
    Results.Ok(await service.GetAsync(UserId(context), roomId, ct)));
focusRooms.MapPost("/{roomId:guid}/timer/start", async (Guid roomId, [FromBody] FocusTimerCommand command, HttpContext context, IFocusTimerService service, CancellationToken ct) =>
    Results.Ok(await service.ApplyAsync(UserId(context), roomId, Partner.Domain.Focus.FocusTimerEventType.Started, command.CommandId, ct)));
focusRooms.MapPost("/{roomId:guid}/timer/pause", async (Guid roomId, [FromBody] FocusTimerCommand command, HttpContext context, IFocusTimerService service, CancellationToken ct) =>
    Results.Ok(await service.ApplyAsync(UserId(context), roomId, Partner.Domain.Focus.FocusTimerEventType.Paused, command.CommandId, ct)));
focusRooms.MapPost("/{roomId:guid}/timer/resume", async (Guid roomId, [FromBody] FocusTimerCommand command, HttpContext context, IFocusTimerService service, CancellationToken ct) =>
    Results.Ok(await service.ApplyAsync(UserId(context), roomId, Partner.Domain.Focus.FocusTimerEventType.Resumed, command.CommandId, ct)));
focusRooms.MapPost("/{roomId:guid}/timer/complete", async (Guid roomId, [FromBody] FocusTimerCommand command, HttpContext context, IFocusTimerService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var result = await service.ApplyAsync(UserId(context), roomId, Partner.Domain.Focus.FocusTimerEventType.Completed, command.CommandId, ct);
    if (result.EventApplied) await analytics.TrackAsync(UserId(context), ProductEvent.FocusSessionCompleted, ct);
    return Results.Ok(result);
});

var goals = app.MapGroup("/api/v1/goals").RequireAuthorization();
goals.MapGet("/categories", () => Results.Ok(Partner.Domain.Goals.GoalCategories.All));
goals.MapPost("/category-suggestions", async ([FromBody] SuggestGoalCategoryCommand command, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.SuggestCategoryAsync(UserId(context), command, ct)));
goals.MapGet("/category-suggestions", async (int? offset, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.ListCategorySuggestionsAsync(UserId(context), offset ?? 0, ct)));
goals.MapPost("/category-suggestions/{id:guid}/withdraw", async (Guid id, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.WithdrawCategorySuggestionAsync(UserId(context), id, ct)));
goals.MapGet("/dashboard", async (HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.GetDashboardAsync(UserId(context), ct)));
goals.MapGet("", async (HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.ListAsync(UserId(context), ct)));
goals.MapGet("/{goalId:guid}", async (Guid goalId, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.GetAsync(UserId(context), goalId, ct)));
goals.MapGet("/{goalId:guid}/streak", async (Guid goalId, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.GetStreakAsync(UserId(context), goalId, ct)));
goals.MapPut("/{goalId:guid}/streak", async (Guid goalId, [FromBody] UpdateGoalStreakCommand command, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.UpdateStreakAsync(UserId(context), goalId, command, ct)));
goals.MapGet("/{goalId:guid}/tasks", async (Guid goalId, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.ListTasksAsync(UserId(context), goalId, ct)));
goals.MapPost("/{goalId:guid}/tasks", async (Guid goalId, [FromBody] CreateGoalTaskCommand command, HttpContext context, IGoalService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var task = await service.CreateTaskAsync(UserId(context), goalId, command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.GoalTaskCreated, ct);
    return Results.Ok(task);
});
goals.MapPost("/{goalId:guid}/tasks/{taskId:guid}/complete", async (Guid goalId, Guid taskId, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.CompleteTaskAsync(UserId(context), goalId, taskId, ct)));
goals.MapPut("/{goalId:guid}", async (Guid goalId, [FromBody] UpdateGoalCommand command, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.UpdateAsync(UserId(context), goalId, command, ct)));
goals.MapPost("/{goalId:guid}/archive", async (Guid goalId, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Ok(await service.ArchiveAsync(UserId(context), goalId, ct)));
goals.MapPost("/{goalId:guid}/metrics", async (Guid goalId, [FromBody] CreateGoalMetricCommand command, HttpContext context, IGoalService service, CancellationToken ct) =>
    Results.Created($"/api/v1/goals/{goalId}", await service.AddMetricAsync(UserId(context), goalId, command, ct)));
goals.MapPost("", async ([FromBody] CreateGoalCommand command, HttpContext context, IGoalService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var goal = await service.CreateAsync(UserId(context), command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.GoalCreated, ct);
    return Results.Created($"/api/v1/goals/{goal.Id}", goal);
});
goals.MapPost("/{goalId:guid}/progress", async (Guid goalId, [FromBody] RecordProgressCommand command, HttpContext context, IGoalService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var progress = await service.RecordProgressAsync(UserId(context), goalId, command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.GoalProgressRecorded, ct);
    return Results.Ok(progress);
});

var challenges = app.MapGroup("/api/v1/challenges").RequireAuthorization();
challenges.MapGet("/achievements", async (int? offset, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.ListAchievementsAsync(UserId(context), offset ?? 0, ct)));
challenges.MapGet("/calendar-counts", async (DateTimeOffset from, DateTimeOffset to, string timezone, string? category, string? type, string? status, string? search,
    HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.CalendarCountsAsync(UserId(context), new(null, category, type, status, search, from, to), timezone, ct)));
challenges.MapGet("/counts", async (string? category, string? type, string? status, string? search,
    HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.CountAsync(UserId(context), new(null, category, type, status, search, null, null), ct)));
challenges.MapGet("", async (int? offset, int? limit, string? view, string? category, string? type, string? status, string? search,
    DateTimeOffset? from, DateTimeOffset? to, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.ListAsync(UserId(context), offset ?? 0, limit ?? 50, new(view, category, type, status, search, from, to), ct)));
challenges.MapPost("", async ([FromBody] CreateChallengeCommand command, HttpContext context, IChallengeService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var challenge = await service.CreateAsync(UserId(context), command, ct);
    await analytics.TrackAsync(UserId(context), ProductEvent.ChallengeCreated, ct);
    return Results.Created($"/api/v1/challenges/{challenge.Id}", challenge);
});
challenges.MapPut("/{challengeId:guid}", async (Guid challengeId, [FromBody] UpdateChallengeCommand command, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.UpdateAsync(UserId(context), challengeId, command, ct)));
challenges.MapPost("/{challengeId:guid}/invitation/accept", async (Guid challengeId, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.DecideInvitationAsync(UserId(context), challengeId, true, ct)));
challenges.MapPost("/{challengeId:guid}/invitation/decline", async (Guid challengeId, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.DecideInvitationAsync(UserId(context), challengeId, false, ct)));
challenges.MapPost("/{challengeId:guid}/leave", async (Guid challengeId, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.LeaveAsync(UserId(context), challengeId, ct)));
challenges.MapPost("/{challengeId:guid}/cancel", async (Guid challengeId, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.CancelAsync(UserId(context), challengeId, ct)));
challenges.MapGet("/{challengeId:guid}/progress", async (Guid challengeId, int? offset, int? limit, HttpContext context, IChallengeService service, CancellationToken ct) =>
    Results.Ok(await service.ListProgressAsync(UserId(context), challengeId, offset ?? 0, limit ?? 50, ct)));
challenges.MapPost("/{challengeId:guid}/progress", async (Guid challengeId, [FromBody] ChallengeProgressCommand command, HttpContext context, IChallengeService service, IProductAnalytics analytics, CancellationToken ct) =>
{
    var result = await service.RecordProgressAsync(UserId(context), challengeId, command, ct);
    if (result.Recorded) await analytics.TrackAsync(UserId(context), ProductEvent.ChallengeProgressRecorded, ct);
    return Results.Ok(result);
});

var activities = app.MapGroup("/api/v1/activities").RequireAuthorization();
activities.MapGet("/counts", async (string? category, string? format, string? city, string? search,
    DateTimeOffset? from, DateTimeOffset? to, HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.CountAsync(UserId(context), new(null, category, format, city, search, from, to), ct)));
activities.MapGet("", async (int? offset, int? limit, string? view, string? category, string? format,
    string? city, string? search, DateTimeOffset? from, DateTimeOffset? to,
    HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.ListAsync(UserId(context), offset ?? 0, limit ?? 30,
        new(view, category, format, city, search, from, to), ct)));
activities.MapPost("", async ([FromBody] CreateActivityCommand command, HttpContext context, IActivityService service, CancellationToken ct) =>
{
    var activity = await service.CreateAsync(UserId(context), command, ct);
    return Results.Created($"/api/v1/activities/{activity.Id}", activity);
});
activities.MapGet("/{activityId:guid}", async (Guid activityId, HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.GetAsync(UserId(context), activityId, ct)));
activities.MapPut("/{activityId:guid}", async (Guid activityId, [FromBody] UpdateActivityCommand command,
    HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.UpdateAsync(UserId(context), activityId, command, ct)));
activities.MapPost("/{activityId:guid}/cancel", async (Guid activityId, HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.CancelAsync(UserId(context), activityId, ct)));
activities.MapPost("/{activityId:guid}/join", async (Guid activityId, HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.JoinAsync(UserId(context), activityId, ct)));
activities.MapPost("/{activityId:guid}/leave", async (Guid activityId, HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.LeaveAsync(UserId(context), activityId, ct)));
activities.MapPost("/{activityId:guid}/requests/{participantUserId}/approve", async (Guid activityId, string participantUserId,
    HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.DecideRequestAsync(UserId(context), activityId, participantUserId, true, ct)));
activities.MapPost("/{activityId:guid}/requests/{participantUserId}/decline", async (Guid activityId, string participantUserId,
    HttpContext context, IActivityService service, CancellationToken ct) =>
    Results.Ok(await service.DecideRequestAsync(UserId(context), activityId, participantUserId, false, ct)));

if (serveSpa)
{
    app.MapFallbackToFile("index.html");
}

app.Run();

static string NormalizePostgresConnectionString(string value)
{
    if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        return value;

    var uri = new Uri(value);
    var userInfo = uri.UserInfo.Split(':', 2);
    var builder = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty
    };
    var query = QueryHelpers.ParseQuery(uri.Query);
    if (query.TryGetValue("sslmode", out var sslMode) && Enum.TryParse<Npgsql.SslMode>(sslMode.ToString(), true, out var parsedSsl))
        builder.SslMode = parsedSsl;
    return builder.ConnectionString;
}

static string UserId(HttpContext context) =>
    context.User.FindFirstValue(ClaimTypes.NameIdentifier)
    ?? throw new UnauthorizedAccessException("Authenticated user id is missing.");

static string PreferredLocale(HttpContext context) =>
    context.Request.Headers.AcceptLanguage.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Any(value => value.StartsWith("tr", StringComparison.OrdinalIgnoreCase)) ? "tr" : "en";

static bool IsLocalDevelopmentRequest(HttpContext context)
{
    var remoteAddress = context.Connection.RemoteIpAddress;
    var origin = context.Request.Headers.Origin.ToString();
    var localOrigin = Uri.TryCreate(origin, UriKind.Absolute, out var parsedOrigin) &&
        (parsedOrigin.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || parsedOrigin.Host == "127.0.0.1" || parsedOrigin.Host == "[::1]");
    return remoteAddress is not null && System.Net.IPAddress.IsLoopback(remoteAddress) && localOrigin;
}

public partial class Program;

public sealed record DeleteAccountCommand(string Password, string ConfirmEmail);
public sealed record DevelopmentRecoveryRequest(string Email);
public sealed record DevelopmentResetPasswordRequest(string Email, string ResetCode, string NewPassword);
public sealed record SetFocusRoomMuteCommand(bool Muted);
public sealed record FocusTimerCommand(Guid CommandId);
