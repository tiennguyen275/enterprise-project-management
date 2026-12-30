using EnterpriseProjectManagement.Api.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.Swagger;

namespace EnterpriseProjectManagement.Tests;

public class SwaggerDocumentTests
{
    [Fact]
    public async Task SwaggerDocument_IsGenerated_IncludingFileUpload()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(TasksController).Assembly);
        builder.Services.AddSwaggerGen();
        await using var app = builder.Build();
        app.MapControllers();

        var document = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

        var upload = document.Paths["/api/Tasks/{id}/attachments"].Operations!
            .Single(operation => operation.Key == HttpMethod.Post).Value;
        var form = upload.RequestBody!.Content!["multipart/form-data"].Schema!;
        Assert.Contains("file", form.Properties!.Keys);
    }
}
