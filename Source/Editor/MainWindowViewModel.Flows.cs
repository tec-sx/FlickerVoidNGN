using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Flows;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Undo;
using Straylight.Framework.Flow;

namespace Straylight.Editor;

/// <summary>The flow graph editor: a flow file on its own canvas tab, held unsaved like the other content files.</summary>
public sealed partial class MainWindowViewModel
{
    private readonly Dictionary<string, FlowGraphViewModel> _openFlows = new Dictionary<string, FlowGraphViewModel>(ContentManager.PathComparer);

    /// <summary>Raised with a flow's path and its graph when one is opened; the window shows it in the file's tab.</summary>
    public event Action<string, FlowGraphViewModel>? FlowRequested;

    /// <summary>The undo history of a flow file a graph tab edits.</summary>
    public UndoHistory GetFlowHistory(string path)
    {
        return _content.GetHistory(path);
    }

    /// <summary>The flow's tab was closed: an undo of its file no longer opens it again.</summary>
    public void CloseFlow(string path)
    {
        _openFlows.Remove(path);
    }

    /// <summary>Edits the flow graph on a canvas with the kinds of node the game declares, its edits held unsaved.</summary>
    private void OpenFlow(string path)
    {
        FlowDocument document;
        try
        {
            document = new FlowDocument(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        FlowNodeTypes types = Viewport.Scene.Game.Flow.Nodes;
        ContentFileFinder files = new ContentFileFinder(_content);
        string title = Path.GetFileNameWithoutExtension(path);
        FlowGraphViewModel graph = new FlowGraphViewModel(title, document.File, types, document.Hold, files.Find, Viewport.Scene);
        if (_openFlows.TryGetValue(path, out FlowGraphViewModel? previous))
        {
            graph.View.ShowAs(previous.View);
        }

        _openFlows[path] = graph;
        FlowRequested?.Invoke(path, graph);
    }

    /// <summary>An undo or a discard of an open flow's file shows the file as it is now.</summary>
    private void ReopenFlows(string fullPath)
    {
        foreach (string path in _openFlows.Keys)
        {
            if (IsPath(path, fullPath))
            {
                OpenFlow(path);
                return;
            }
        }
    }
}
