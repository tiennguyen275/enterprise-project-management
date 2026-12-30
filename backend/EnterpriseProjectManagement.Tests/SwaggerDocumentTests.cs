using System.Text.Json;
using EnterpriseProjectManagement.Api.Controllers;
using EnterpriseProjectManagement.Api.Documentation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;

namespace EnterpriseProjectManagement.Tests;

public class SwaggerDocumentTests
{
    [Fact]
    public async Task SwaggerDocument_IsGenerated_IncludingFileUpload()
    {
        var document = await GenerateDocumentAsync();

        var upload = document.Paths["/api/Tasks/{id}/attachments"].Operations!
            .Single(operation => operation.Key == HttpMethod.Post).Value;
        var form = upload.RequestBody!.Content!["multipart/form-data"].Schema!;
        Assert.Contains("file", form.Properties!.Keys);
    }

    [Fact]
    public async Task SwaggerDocument_AppliesBearerTokenToRequests()
    {
        var document = await GenerateDocumentAsync();

        Assert.Contains(JwtBearerDefaults.AuthenticationScheme, document.Components!.SecuritySchemes!.Keys);

        using var writer = new StringWriter();
        document.SerializeAsV3(new OpenApiJsonWriter(writer));
        using var json = JsonDocument.Parse(writer.ToString());
        var requirement = Assert.Single(json.RootElement.GetProperty("security").EnumerateArray());
        Assert.True(requirement.TryGetProperty(JwtBearerDefaults.AuthenticationScheme, out _));
    }

    private static async Task<OpenApiDocument> GenerateDocumentAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(TasksController).Assembly);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.AddApiDocumentation();
        await using var app = builder.Build();
        app.MapControllers();

        return await app.Services.GetRequiredService<IAsyncSwaggerProvider>().GetSwaggerAsync("v1");
    }
}
