using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Attendance.Application.Authorization;
using Attendance.Application.Attendance;
using Attendance.Application.People;
using Attendance.Application.Sites;
using Attendance.Application.Cards;
using Attendance.Application.Terminals;
using Attendance.Application.Roster;
using Attendance.Application.ScanEvents;
using Attendance.Contracts.Synchronization;
using Attendance.Domain.Attendance;
using Attendance.Infrastructure.SqlServer.Services;
using Attendance.Server.Components;
using Attendance.Server.Components.Account;
using Attendance.Server.Data;
using Attendance.Server.Api;
using Attendance.Server.Features.Admin;
using Attendance.Server.Features.Admin.Localization;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using Attendance.Infrastructure.SqlServer;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddAttendanceSqlServer(builder.Configuration);
builder.Services.AddAdminPresentation();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AttendancePolicies.ManageUsers, policy => policy.RequireRole(AttendanceRoles.Administrator))
    .AddPolicy(AttendancePolicies.ManageSites, policy => policy.RequireRole(AttendanceRoles.Administrator))
    .AddPolicy(AttendancePolicies.ManagePeople, policy => policy.RequireRole(AttendanceRoles.Administrator, AttendanceRoles.AttendanceManager))
    .AddPolicy(AttendancePolicies.ViewAttendance, policy => policy.RequireRole(AttendanceRoles.Administrator, AttendanceRoles.AttendanceManager, AttendanceRoles.Auditor, AttendanceRoles.ReadOnlyOperator))
    .AddPolicy(AttendancePolicies.CreateCorrection, policy => policy.RequireRole(AttendanceRoles.Administrator, AttendanceRoles.AttendanceManager))
    .AddPolicy(AttendancePolicies.ReconcileAttendance, policy => policy.RequireRole(AttendanceRoles.Administrator, AttendanceRoles.AttendanceManager))
    .AddPolicy(AttendancePolicies.ViewAudit, policy => policy.RequireRole(AttendanceRoles.Administrator, AttendanceRoles.Auditor))
    .AddPolicy(AttendancePolicies.SyncTerminal, policy => policy.RequireAssertion(_ => true))
    .AddPolicy(AttendancePolicies.SyncRoster, policy => policy.RequireAssertion(_ => true));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

var app = builder.Build();

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en-US"),
    SupportedCultures = [new CultureInfo("en-US"), new CultureInfo("zh-TW"), new CultureInfo("ja-JP")],
    SupportedUICultures = [new CultureInfo("en-US"), new CultureInfo("zh-TW"), new CultureInfo("ja-JP")]
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/api/v1/sync/scan-events", async (
        HttpContext httpContext,
        SyncScanEventsRequest request,
        ITerminalCredentialValidator credentialValidator,
        IScanEventIngestor ingestor,
        CancellationToken cancellationToken) =>
    {
        var credential = httpContext.Request.Headers["X-Terminal-Credential"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(credential))
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Terminal authentication required", type: "https://attendance.local/problems/terminal-authentication");
        }

        var validation = await credentialValidator.ValidateAsync(request.TerminalId, credential, cancellationToken);
        if (!validation.IsValid)
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Terminal credential is invalid or revoked", detail: validation.ReasonCode, type: "https://attendance.local/problems/terminal-authentication");
        }

        try
        {
            return Results.Ok(await ingestor.IngestAsync(request, cancellationToken));
        }
        catch (ScanIngestionValidationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid synchronization request", detail: exception.ReasonCode, type: "https://attendance.local/problems/invalid-sync-request");
        }
    })
    .WithName("SyncScanEvents")
    .WithTags("Synchronization")
    .AllowAnonymous();

app.MapGet("/api/v1/sync/roster", async (
        HttpContext httpContext,
        string? cursor,
        IRosterSyncService rosterService,
        ITerminalCredentialValidator credentialValidator,
        CancellationToken cancellationToken) =>
    {
        var terminalHeader = httpContext.Request.Headers["X-Terminal-Id"].FirstOrDefault();
        var credential = httpContext.Request.Headers["X-Terminal-Credential"].FirstOrDefault();
        if (!Guid.TryParse(terminalHeader, out var terminalId) || string.IsNullOrWhiteSpace(credential))
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Terminal authentication required", type: "https://attendance.local/problems/terminal-authentication");
        }

        var validation = await credentialValidator.ValidateAsync(terminalId, credential, cancellationToken);
        if (!validation.IsValid)
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Terminal credential is invalid or revoked", detail: validation.ReasonCode, type: "https://attendance.local/problems/terminal-authentication");
        }

        try
        {
            return Results.Ok(await rosterService.GetAsync(terminalId, cursor, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Roster unavailable", detail: exception.Message, type: "https://attendance.local/problems/roster-unavailable");
        }
    })
    .WithName("SyncRoster")
    .WithTags("Synchronization")
    .AllowAnonymous();

app.MapPost("/api/v1/manual-attendance-entries", async (
        HttpContext httpContext,
        ManualAttendanceEntryRequest request,
        IManualAttendanceEntryService manualEntryService,
        ITerminalCredentialValidator terminalCredentialValidator,
        IAuthorizationService authorizationService,
        Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery,
        CancellationToken cancellationToken) =>
    {
        var terminalHeader = httpContext.Request.Headers["X-Terminal-Id"].FirstOrDefault();
        var terminalCredential = httpContext.Request.Headers["X-Terminal-Credential"].FirstOrDefault();
        string? actorId;
        if (Guid.TryParse(terminalHeader, out var terminalId) && !string.IsNullOrWhiteSpace(terminalCredential))
        {
            var terminalValidation = await terminalCredentialValidator.ValidateAsync(terminalId, terminalCredential, cancellationToken);
            if (!terminalValidation.IsValid || terminalValidation.Terminal is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Terminal credential is invalid or revoked", detail: terminalValidation.ReasonCode, type: "https://attendance.local/problems/terminal-authentication");
            }

            if (request.SiteId != terminalValidation.Terminal.SiteId)
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Terminal cannot submit for this site", type: "https://attendance.local/problems/terminal-site-mismatch");
            }

            actorId = $"terminal:{terminalId:D}";
        }
        else
        {
            var authorization = await authorizationService.AuthorizeAsync(httpContext.User, AttendancePolicies.CreateCorrection);
            if (!authorization.Succeeded)
            {
                return httpContext.User.Identity?.IsAuthenticated == true
                    ? Results.Forbid()
                    : Results.Unauthorized();
            }

            try
            {
                await antiforgery.ValidateRequestAsync(httpContext);
            }
            catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "A valid antiforgery token is required",
                    type: "https://attendance.local/problems/antiforgery");
            }

            actorId = ApiActor.GetCurrentActor(httpContext);
        }

        if (string.IsNullOrWhiteSpace(actorId))
        {
            return Results.Unauthorized();
        }

        var response = await manualEntryService.RecordAsync(request, actorId, cancellationToken);
        return response.Accepted || response.Duplicate
            ? Results.Ok(response)
            : Results.BadRequest(response);
    })
    .WithName("CreateManualAttendanceEntry")
    .WithTags("Attendance")
    .AllowAnonymous();

app.MapPost("/api/v1/attendance/projections/reconcile", async (
        int? limit,
        IAttendanceProjectionReconciler reconciler,
        CancellationToken cancellationToken) => Results.Ok(new
        {
            processed = await reconciler.ProcessPendingAsync(limit ?? 100, cancellationToken)
        }))
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ReconcileAttendance)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapGet("/api/v1/sites/{siteId:guid}/attendance-policies", async (
        Guid siteId,
        bool includeDrafts,
        IAttendancePolicyManagementService policyService,
        CancellationToken cancellationToken) =>
    Results.Ok((await policyService.ListAsync(siteId, includeDrafts, cancellationToken)).Select(ToPolicyResponse)))
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ViewAttendance);

app.MapPost("/api/v1/sites/{siteId:guid}/attendance-policies", async (
        Guid siteId,
        AttendancePolicyCreateRequest request,
        HttpContext httpContext,
        IAttendancePolicyManagementService policyService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        if (!Enum.TryParse<AttendancePolicyMode>(request.Mode, true, out var mode))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance policy mode is invalid", detail: "unsupported_policy_mode", type: "https://attendance.local/problems/attendance-policy");
        }

        try
        {
            var policy = await policyService.CreateAsync(
                siteId,
                mode,
                TimeSpan.FromSeconds(request.DuplicateWindowSeconds),
                request.Activate,
                actorId,
                cancellationToken);
            return Results.Created($"/api/v1/sites/{siteId:D}/attendance-policies/{policy.Id:D}", ToPolicyResponse(policy));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance policy is invalid", detail: exception.Message, type: "https://attendance.local/problems/attendance-policy");
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Attendance policy could not be created", detail: exception.Message, type: "https://attendance.local/problems/attendance-policy");
        }
    })
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/attendance-policies/{policyId:guid}/activate", async (
        Guid policyId,
        HttpContext httpContext,
        IAttendancePolicyManagementService policyService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            return Results.Ok(ToPolicyResponse(await policyService.ActivateAsync(policyId, actorId, cancellationToken)));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance policy is invalid", detail: exception.Message, type: "https://attendance.local/problems/attendance-policy");
        }
        catch (InvalidOperationException exception)
        {
            var statusCode = exception.Message == "policy_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
            return Results.Problem(statusCode: statusCode, title: "Attendance policy could not be activated", detail: exception.Message, type: "https://attendance.local/problems/attendance-policy");
        }
    })
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/attendance/corrections", async (
        AttendanceCorrectionRequest request,
        HttpContext httpContext,
        IAttendanceCorrectionService correctionService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            var correction = await correctionService.AppendAsync(
                request.AdjustmentId,
                request.TargetType,
                request.TargetId,
                request.AdjustmentType,
                request.Reason,
                actorId,
                request.PayloadJson,
                request.SupersedesAdjustmentId,
                cancellationToken);
            return Results.Created($"/api/v1/attendance/corrections/{correction.Id:D}", ToCorrectionResponse(correction));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance correction is invalid", detail: exception.Message, type: "https://attendance.local/problems/attendance-correction");
        }
        catch (InvalidOperationException exception)
        {
            var statusCode = exception.Message == "idempotency_conflict" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
            return Results.Problem(statusCode: statusCode, title: "Attendance correction could not be recorded", detail: exception.Message, type: "https://attendance.local/problems/attendance-correction");
        }
    })
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.CreateCorrection)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/attendance/corrections/{adjustmentId:guid}/reverse", async (
        Guid adjustmentId,
        AttendanceReversalRequest request,
        HttpContext httpContext,
        IAttendanceCorrectionService correctionService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        if (request.AdjustmentId != adjustmentId)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance reversal target mismatch", type: "https://attendance.local/problems/attendance-correction");
        }

        try
        {
            var reversal = await correctionService.ReverseAsync(request.ReversalId, adjustmentId, request.Reason, actorId, cancellationToken);
            return Results.Created($"/api/v1/attendance/corrections/{reversal.Id:D}", ToCorrectionResponse(reversal));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Attendance reversal is invalid", detail: exception.Message, type: "https://attendance.local/problems/attendance-correction");
        }
        catch (InvalidOperationException exception)
        {
            var statusCode = exception.Message == "adjustment_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
            return Results.Problem(statusCode: statusCode, title: "Attendance reversal could not be recorded", detail: exception.Message, type: "https://attendance.local/problems/attendance-correction");
        }
    })
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.CreateCorrection)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapGet("/api/v1/attendance/corrections/{targetType}/{targetId:guid}", async (
        string targetType,
        Guid targetId,
        IAttendanceCorrectionService correctionService,
        CancellationToken cancellationToken) =>
    Results.Ok((await correctionService.ListEffectiveAsync(targetType, targetId, cancellationToken)).Select(ToCorrectionResponse)))
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ViewAttendance);

app.MapPost("/api/v1/attendance/projections/rebuild", async (
        AttendanceProjectionRebuildRequest request,
        IAttendanceProjectionRebuilder rebuilder,
        CancellationToken cancellationToken) =>
    {
        try
        {
            var result = await rebuilder.RebuildAsync(
                new AttendanceProjectionScope(request.EmployeeId, request.SiteId, request.FromUtc, request.ToUtc, request.ProjectionKey),
                cancellationToken);
            return Results.Ok(result);
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Projection rebuild scope is invalid", detail: exception.Message, type: "https://attendance.local/problems/projection-rebuild");
        }
    })
    .WithTags("Attendance")
    .RequireAuthorization(AttendancePolicies.ReconcileAttendance)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapGet("/api/v1/employees", async (
        string? search,
        bool includeInactive,
        int? limit,
        IPeopleManagementService peopleService,
        CancellationToken cancellationToken) => Results.Ok(await peopleService.SearchEmployeesAsync(search, includeInactive, limit ?? 100, cancellationToken)))
    .WithTags("People")
    .RequireAuthorization(AttendancePolicies.ManagePeople);

app.MapPost("/api/v1/employees", async (
        EmployeeCreateRequest request,
        HttpContext httpContext,
        IPeopleManagementService peopleService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            return Results.Created($"/api/v1/employees", await peopleService.CreateEmployeeAsync(request.EmployeeNumber, request.DisplayName, actorId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Employee could not be created", detail: exception.Message, type: "https://attendance.local/problems/employee");
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Employee request is invalid", detail: exception.Message, type: "https://attendance.local/problems/employee");
        }
    })
    .WithTags("People")
    .RequireAuthorization(AttendancePolicies.ManagePeople)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapGet("/api/v1/sites", async (bool includeInactive, ISiteManagementService siteService, CancellationToken cancellationToken) => Results.Ok(await siteService.ListSitesAsync(includeInactive, cancellationToken)))
    .WithTags("Sites")
    .RequireAuthorization(AttendancePolicies.ViewAttendance);

app.MapPost("/api/v1/sites", async (
        SiteCreateRequest request,
        HttpContext httpContext,
        ISiteManagementService siteService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            return Results.Created($"/api/v1/sites", await siteService.CreateSiteAsync(request.Name, request.TimeZoneId, actorId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Site could not be created", detail: exception.Message, type: "https://attendance.local/problems/site");
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Site request is invalid", detail: exception.Message, type: "https://attendance.local/problems/site");
        }
    })
    .WithTags("Sites")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/terminals", async (
        TerminalCreateRequest request,
        HttpContext httpContext,
        ITerminalManagementService terminalService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            return Results.Created($"/api/v1/terminals", await terminalService.RegisterAsync(request.SiteId, request.Name, actorId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Terminal could not be registered", detail: exception.Message, type: "https://attendance.local/problems/terminal");
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Terminal request is invalid", detail: exception.Message, type: "https://attendance.local/problems/terminal");
        }
    })
    .WithTags("Terminals")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/terminals/{terminalId:guid}/credentials", async (
        Guid terminalId,
        HttpContext httpContext,
        ITerminalManagementService terminalService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            var issued = await terminalService.IssueCredentialAsync(terminalId, actorId, cancellationToken);
            return Results.Ok(new { issued.Terminal, credential = issued.PlaintextCredential });
        }
        catch (InvalidOperationException exception)
        {
            var statusCode = exception.Message == "terminal_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
            return Results.Problem(statusCode: statusCode, title: "Terminal credential could not be issued", detail: exception.Message, type: "https://attendance.local/problems/terminal-credential");
        }
    })
    .WithTags("Terminals")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapDelete("/api/v1/terminals/{terminalId:guid}/credentials", async (
        Guid terminalId,
        HttpContext httpContext,
        ITerminalManagementService terminalService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            await terminalService.RevokeCredentialAsync(terminalId, actorId, cancellationToken);
            return Results.NoContent();
        }
        catch (InvalidOperationException exception)
        {
            var statusCode = exception.Message == "terminal_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
            return Results.Problem(statusCode: statusCode, title: "Terminal credential could not be revoked", detail: exception.Message, type: "https://attendance.local/problems/terminal-credential");
        }
    })
    .WithTags("Terminals")
    .RequireAuthorization(AttendancePolicies.ManageSites)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

app.MapPost("/api/v1/card-assignments", async (
        CardAssignmentCreateRequest request,
        HttpContext httpContext,
        ICardAssignmentService cardAssignmentService,
        CancellationToken cancellationToken) =>
    {
        var actorId = ApiActor.GetCurrentActor(httpContext);
        if (actorId is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            var assignment = await cardAssignmentService.AssignAsync(
                request.CardIdentifier,
                request.EmployeeId,
                request.SiteId,
                request.EffectiveFromUtc,
                request.EffectiveToUtc,
                actorId,
                cancellationToken);
            return Results.Created($"/api/v1/card-assignments", new
            {
                assignment.Id,
                assignment.EmployeeId,
                assignment.SiteId,
                assignment.EffectiveFromUtc,
                assignment.EffectiveToUtc,
                CardIdentifier = ApiCardIdentifier.Mask(assignment.CardIdentifier)
            });
        }
        catch (InvalidOperationException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Card assignment could not be created", detail: exception.Message, type: "https://attendance.local/problems/card-assignment");
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Card assignment is invalid", detail: exception.Message, type: "https://attendance.local/problems/card-assignment");
        }
    })
    .WithTags("People")
    .RequireAuthorization(AttendancePolicies.ManagePeople)
    .WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute(true));

static AttendancePolicyResponse ToPolicyResponse(AttendancePolicySummary policy) => new(
    policy.Id,
    policy.SiteId,
    policy.Version,
    policy.Mode.ToString(),
    checked((int)policy.DuplicateWindow.TotalSeconds),
    policy.IsActive,
    policy.CreatedAtUtc,
    policy.ActivatedAtUtc,
    policy.ActivatedBy);

static AttendanceCorrectionResponse ToCorrectionResponse(AttendanceCorrectionSummary correction) => new(
    correction.Id,
    correction.TargetType,
    correction.TargetId,
    correction.AdjustmentType,
    correction.Reason,
    correction.CreatedBy,
    correction.CreatedAtUtc,
    correction.PayloadJson,
    correction.ReversesAdjustmentId,
    correction.SupersedesAdjustmentId);

app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

app.Run();

public partial class Program;
