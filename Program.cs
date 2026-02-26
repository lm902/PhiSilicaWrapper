using Microsoft.AspNetCore.Mvc;
using Microsoft.Windows.AI.Text;
using PhiSilicaWrapper;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddSingleton<Lazy<Task<LanguageModel>>>(sp => new Lazy<Task<LanguageModel>>(async () => 
{
    var featureId = "com.microsoft.windows.ai.languagemodel";
    var token = "KlJSZxwW5ECQmIcUN4ctww==";
    var unlockResult = Windows.ApplicationModel.LimitedAccessFeatures.TryUnlockFeature(featureId, token, "Testing Phi Silica wrapper");

    if (unlockResult.Status != Windows.ApplicationModel.LimitedAccessFeatureStatus.Available &&
        unlockResult.Status != Windows.ApplicationModel.LimitedAccessFeatureStatus.AvailableWithoutToken)
    {
        Console.WriteLine($"WARNING: Failed to unlock LAF '{featureId}'. Status: {unlockResult.Status}");
    }

    try 
    {
        return await LanguageModel.CreateAsync();
    }
    catch (Exception ex)
    {
        throw new Exception($"LanguageModel.CreateAsync failed: {ex.Message}", ex);
    }
}));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPost("/v1/chat/completions", async ([FromBody] ChatCompletionRequest req, [FromServices] Lazy<Task<LanguageModel>> lazyModel) =>
{
    try 
    {
        var model = await lazyModel.Value;
        
        var promptString = "";
        foreach (var msg in req.Messages)
        {
            promptString += $"<|im_start|>{msg.Role}\n{msg.Content}<|im_end|>\n";
        }
        promptString += "<|im_start|>assistant\n";

        var response = await model.GenerateResponseAsync(promptString);
        
        var apiResponse = new ChatCompletionResponse
        {
            Model = req.Model,
            Choices = new List<ChatChoice>
            {
                new ChatChoice
                {
                    Message = new ChatMessage
                    {
                        Role = "assistant",
                        Content = response.Text
                    }
                }
            }
        };

        return Results.Ok(apiResponse);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.ToString(), statusCode: 500);
    }
});

app.Run("http://localhost:5158");
