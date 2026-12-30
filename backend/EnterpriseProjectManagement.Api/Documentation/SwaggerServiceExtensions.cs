using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;

namespace EnterpriseProjectManagement.Api.Documentation;

public static class SwaggerServiceExtensions
{
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        return services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Enterprise Project Management API",
                Version = "v1",
                Description = "Hệ thống Quản lý và Điều phối Dự án Doanh nghiệp theo mô hình Clean Architecture"
            });

            options.InferSecuritySchemes();
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = []
            });
        });
    }
}
