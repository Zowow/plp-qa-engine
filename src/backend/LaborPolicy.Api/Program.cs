using LaborPolicy.Core.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Jwt:Authority"];
        options.Audience = builder.Configuration["Jwt:Audience"];
        options.MapInboundClaims = false;
        
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RoleClaimType = CustomClaims.Role,
            NameClaimType = CustomClaims.UserId
        };

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                // Graceful Degradation: If JWKS is unreachable & cache expired
                if (context.Exception is SecurityTokenSignatureKeyNotFoundException || 
                    context.Exception is InvalidOperationException)
                {
                    context.Response.StatusCode = 503;
                    context.Response.ContentType = "application/json";
                    return context.Response.WriteAsync("{\"error\": \"Authentication service temporarily unavailable\"}");
                }
                return Task.CompletedTask;
            }
        };
    });

// Configure Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AllowAllAuthenticated", policy =>
        policy.RequireAuthenticatedUser());

    options.AddPolicy("RequireSuperAdmin", policy =>
        policy.RequireClaim(CustomClaims.Role, Roles.SuperAdmin));

    options.AddPolicy("RequireHRAdminOrSuperAdmin", policy =>
        policy.RequireClaim(CustomClaims.Role, Roles.HRAdmin, Roles.SuperAdmin));

    options.AddPolicy("RequireDepartmentHead", policy =>
        policy.RequireClaim(CustomClaims.Role, Roles.DepartmentHead));
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// IMPORTANT: Authentication must be registered before Authorization
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Health endpoint (unauthenticated)
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }))
   .AllowAnonymous();

app.Run();

public partial class Program { }
