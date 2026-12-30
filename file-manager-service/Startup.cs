using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Text;

namespace Gov.Lclb.Cllb.Services.FileManager
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        // For more information on how to configure your application, visit https://go.microsoft.com/fwlink/?LinkID=398940
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddAzureBlobStorage(Configuration);
            services.AddHostedService<BlobStorageStartupService>();
            services.AddTransient<Func<ISharePointFileManager>>(provider =>
                () => SharePointFileManager.Create(Configuration, provider.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>())
            );

            if (!string.IsNullOrEmpty(Configuration["JWT_TOKEN_KEY"]))
                // Configure JWT authentication
                services
                    .AddAuthentication(o =>
                    {
                        o.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                        o.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                    })
                    .AddJwtBearer(o =>
                    {
                        o.SaveToken = true;
                        o.RequireHttpsMetadata = false;
                        o.TokenValidationParameters = new TokenValidationParameters
                        {
                            RequireExpirationTime = false,
                            ValidIssuer = Configuration["JWT_VALID_ISSUER"],
                            ValidAudience = Configuration["JWT_VALID_AUDIENCE"],
                            IssuerSigningKey = new SymmetricSecurityKey(
                                Encoding.UTF8.GetBytes(Configuration["JWT_TOKEN_KEY"])
                            )
                        };
                    });

            services.AddAuthorization();

            // Add CORS to allow js-based calls from Dynamics
            services.AddCors(o =>
                o.AddPolicy(
                    "AllowAll",
                    builder =>
                    {
                        builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
                    }
                )
            );

            services.AddGrpc(options =>
            {
                options.EnableDetailedErrors = true;
                options.MaxReceiveMessageSize = null; // disable limit
                options.MaxSendMessageSize = null; // disable limit
            });

            services.AddControllers();

            services.AddScoped<FileManagerService>();

            // health checks.
            services.AddHealthChecks().AddCheck("file-manager-service", () => HealthCheckResult.Healthy("OK"));
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseCors("AllowAll");

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGrpcService<FileManagerService>();

                endpoints.MapControllers();

                endpoints.MapHealthChecks(
                    "/hc/ready",
                    new HealthCheckOptions
                    {
                        Predicate = _ => true,
                        ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                    }
                );

                endpoints.MapHealthChecks(
                    "/hc/live",
                    new HealthCheckOptions
                    {
                        // Exclude all checks and return a 200-Ok.
                        Predicate = _ => false
                    }
                );

                endpoints.MapGet(
                    "/",
                    async context =>
                    {
                        await context.Response.WriteAsync(
                            "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909"
                        );
                    }
                );
            });
        }
    }
}
