# Phi Silica Wrapper

A lightweight, C# .NET 10 Web API wrapper that exposes the native Windows App SDK (`Microsoft.Windows.AI.Text.LanguageModel`) capabilities of the local Phi Silica model running on Copilot+ PCs via a standard OpenAI-compatible REST API. 

## Features
- **OpenAI Compatibility**: Complete support for the `/v1/chat/completions` endpoint, designed as a seamless drop-in replacement for OpenAI-compatible clients like LangChain, AutoGen, Chat UI, etc.
- **Hardware Acceleration**: Executes locally on your device's Neural Processing Unit (NPU), resulting in high throughput and extremely low power consumption via the `Microsoft.WindowsAppSDK.AI` subsystem.
- **Streaming Output**: Full support for Server-Sent Events (SSE) using the `stream: true` request body parameter for real-time token-by-token generation.
- **No Packaging Required**: Explicitly designed as an unpackaged C# app, using debug application identities and `winappcli` to bind the necessary Windows capability permissions without requiring MSIX deployment.
- **LAF Unlocking Built-in**: Bypasses the Limited Access Feature (LAF) authorization process automatically on startup with a test token.

## Prerequisites
- A Copilot+ PC (requires NPU presence and the Phi Silica model on-device).
- Windows 11 Version 24H2 or newer.
- .NET 10 SDK (Preview) or .NET 9.0 SDK, if explicitly altered in the `.csproj`.
- `winappcli` (available through `npm install -g winappcli` or similar) to handle the unpackage installation.

## Setup & Deployment

1. **Install Dependencies**: Ensure you have installed the required dependencies, primarily `.NET 10 SDK` and `Microsoft.WindowsAppSDK.AI`.
2. **Register Unpackaged Identity**: Since the application requires elevated capabilities (`com.microsoft.windows.ai.languagemodel`, `runFullTrust`, and standard `LAF` unlock capability) without being packaged in an MSIX container, you must register a sparse package identity. This project includes an `AppxManifest.xml` located in `.winapp/debug/`. Run:
   ```powershell
   winappcli create-debug-identity --manifest .winapp/debug/appxmanifest.xml
   ```
   *Note: This generates a `.debug` executable in `shell:AppsFolder`. Launch the application using the generated sparse identity:*
   ```powershell
   Start-Process shell:AppsFolder\PhiSilicaWrapper.debug_1b7q5sa4bwdpa!App.debug
   ```
3. **Run Application normally**: In future commands or build steps, you can execute standard `dotnet build` but always invoke the host from the `shell:AppsFolder` mapping rather than `dotnet run`.

## Usage & Endpoints

By default, the API binds to `http://localhost:5158`.

### `POST /v1/chat/completions`

Accepts standard Chat Completion payloads.

#### Simple Request
```bash
curl -X POST "http://localhost:5158/v1/chat/completions" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "phi-silica",
    "messages": [
      {
        "role": "user",
        "content": "Why is the sky blue?"
      }
    ]
  }'
```

#### Streaming Request
Use the `-N` curl flag to keep the output pipe open.
```bash
curl -N -s -X POST "http://localhost:5158/v1/chat/completions" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "phi-silica",
    "stream": true,
    "messages": [
      {
        "role": "system",
        "content": "You are a helpful assistant."
      },
      {
        "role": "user",
        "content": "Write a short poem about coding."
      }
    ]
  }'
```

## Known Limitations & Architecture Notes
- **Determinism (Temperature is ignored)**: Due to the underlying inference path on the Copilot+ PC NPU using the `Windows App SDK` 1.8 API, generation is heavily deterministic. While OpenAI-compatible schemas accept `temperature` and `top_p`, passing these values directly to the native `LanguageModelOptions` causes instability and generation failures. The Wrapper accepts these variables via HTTP to prevent client crashing, but they are discarded before the Native interop. Emitting identical prompts will currently result in identical responses.
- **Max Tokens Constraints**: Parameter restrictions natively block specific option objects depending on your device's exact generation configurations.
- **Port Locking**: Standard C# debuggers like `dotnet watch` drop and restart the `.exe` dynamically. Since this app registers as a sparse MSIX file, a ghost instance of `PhiSilicaWrapper.exe` might persist. The included PowerShell commands commonly demonstrate the use of `Stop-Process -Name "PhiSilicaWrapper" -Force` prior to building.
