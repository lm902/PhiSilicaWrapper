using Microsoft.AspNetCore.Mvc;
using Microsoft.Windows.AI.Text;
using PhiSilicaWrapper;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();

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

        if (req.Stream)
        {
            var responseStream = app.Services.GetRequiredService<IHttpContextAccessor>().HttpContext!.Response;
            responseStream.Headers.ContentType = "text/event-stream";

            var channel = System.Threading.Channels.Channel.CreateUnbounded<string>();
            var asyncOp = model.GenerateResponseAsync(promptString);
            
            asyncOp.Progress = (info, progress) =>
            {
                channel.Writer.TryWrite(progress);
            };

            asyncOp.Completed = (info, status) =>
            {
                if (status == Windows.Foundation.AsyncStatus.Error)
                {
                    channel.Writer.Complete(info.ErrorCode);
                }
                else
                {
                    channel.Writer.Complete();
                }
            };

            string previousText = "";

            await foreach (var progressText in channel.Reader.ReadAllAsync())
            {
                string deltaText = "";
                if (progressText.StartsWith(previousText))
                {
                    deltaText = progressText.Substring(previousText.Length);
                }
                else
                {
                    deltaText = progressText;
                }
                previousText = progressText;

                if (string.IsNullOrEmpty(deltaText)) continue;

                var chunk = new ChatCompletionChunkResponse
                {
                    Model = req.Model ?? "phi-silica",
                    Choices = new List<ChatChunkChoice>
                    {
                        new ChatChunkChoice
                        {
                            Delta = new ChatMessage
                            {
                                Role = "assistant",
                                Content = deltaText
                            }
                        }
                    }
                };

                await responseStream.WriteAsync($"data: {System.Text.Json.JsonSerializer.Serialize(chunk)}\n\n");
                await responseStream.Body.FlushAsync();
            }

            // Send standard SSE closing sequence
            await responseStream.WriteAsync("data: [DONE]\n\n");
            await responseStream.Body.FlushAsync();
            
            return Results.Empty;
        }
        else
        {
            var response = await model.GenerateResponseAsync(promptString);
            
            var apiResponse = new ChatCompletionResponse
            {
                Model = req.Model ?? "phi-silica",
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
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.ToString(), statusCode: 500);
    }
});

app.Run("http://localhost:5158");
