using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;

namespace Straylight.Tools.VisualStudio;

/// <summary>Starts the language server (<c>Source/Tools/Language</c>), which lies beside the extension, for the first of our files that is opened.</summary>
[Export(typeof(ILanguageClient))]
[ContentType(StraylightContent.Name)]
internal sealed class StraylightClient : ILanguageClient
{
    private const string Server = "Server/Straylight.Tools.Language.dll";

    public event AsyncEventHandler<EventArgs>? StartAsync;

    // Visual Studio listens to it, but the server ends only with Visual Studio.
    public event AsyncEventHandler<EventArgs>? StopAsync
    {
        add
        {
        }
        remove
        {
        }
    }

    public string Name
    {
        get
        {
            return "Straylight";
        }
    }

    public IEnumerable<string>? ConfigurationSections
    {
        get
        {
            return null;
        }
    }

    public object? InitializationOptions
    {
        get
        {
            return null;
        }
    }

    public IEnumerable<string>? FilesToWatch
    {
        get
        {
            return null;
        }
    }

    public bool ShowNotificationOnInitializeFailed
    {
        get
        {
            return true;
        }
    }

    public Task<Connection?> ActivateAsync(CancellationToken token)
    {
        string folder = Path.GetDirectoryName(typeof(StraylightClient).Assembly.Location);
        string server = Path.Combine(folder, Server);
        ProcessStartInfo start = new ProcessStartInfo("dotnet", "\"" + server + "\"");
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        Process process = Process.Start(start);
        Connection connection = new Connection(process.StandardOutput.BaseStream, process.StandardInput.BaseStream);
        return Task.FromResult<Connection?>(connection);
    }

    public Task OnLoadedAsync()
    {
        return StartAsync.InvokeAsync(this, EventArgs.Empty);
    }

    public Task OnServerInitializedAsync()
    {
        return Task.CompletedTask;
    }

    public Task<InitializationFailureContext?> OnServerInitializeFailedAsync(ILanguageClientInitializationInfo initializationState)
    {
        InitializationFailureContext failure = new InitializationFailureContext();
        failure.FailureMessage = "The Straylight language server did not start; it needs the .NET SDK the engine is built with. " + initializationState.StatusMessage;
        return Task.FromResult<InitializationFailureContext?>(failure);
    }
}
