using Microsoft.EntityFrameworkCore;
using FluentValidation;
using FluentValidation.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure(3)));

// Repositories
builder.Services.AddScoped<IStoreRepository,      StoreRepository>();
builder.Services.AddScoped<IOrderBatchRepository, OrderBatchRepository>();
builder.Services.AddScoped<IInventoryRepository,  InventoryRepository>();
builder.Services.AddScoped<IManifestRepository,   ManifestRepository>();
builder.Services.AddScoped<IRouteRepository,      RouteRepository>();
builder.Services.AddScoped<IUnitOfWork,           UnitOfWork>();

// Handlers
builder.Services.AddScoped<ClaimStockHandler>();
builder.Services.AddScoped<DispatchBatchHandler>();
builder.Services.AddScoped<GetPendingOrdersHandler>();
builder.Services.AddScoped<GetDeliveryClusterHandler>();
builder.Services.AddScoped<GetLowStockAlertsHandler>();

// Validation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<DispatchRequestValidator>();

// API
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "OmniShelfLink API", Version = "v1" });
    c.EnableAnnotations();
});

// CORS for Angular frontend
builder.Services.AddCors(options =>
    options.AddPolicy("AllowAngular", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAngular");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
