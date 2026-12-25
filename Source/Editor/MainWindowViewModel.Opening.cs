using System.ComponentModel;
using System.Diagnostics;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Models;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups;
using Straylight.Editor.Documents;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    private void HandleContentRemoved(string root)
    {
        bool Removed(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string full = _content.GetFullPath(path);
            return ContentManager.ContainsPath(root, full);
        }

        bool UsesRemovedMap(SetupEditorViewModel? setup)
        {
            if (setup is not null)
            {
                foreach (string map in setup.Setup.PreviewMotions)
                {
                    if (Removed(map))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        for (int index = Documents.Documents.Count - 1; index >= 0; index--)
        {
            EditorDocument document = Documents.Documents[index];
            _openSetups.TryGetValue(document.Key, out SetupEditorViewModel? setup);
            if (document.IsFile && (Removed(document.Key) || UsesRemovedMap(setup)))
            {
                Documents.Close(document);
            }
        }

        if (Removed(_dataPath))
        {
            CloseData();
        }

        if (Removed(_mood?.Path))
        {
            ShowSceneMood();
        }

        if (Removed(DayDockPath))
        {
            CloseDayDock();
            Viewport.Scene.EnvironmentOverride = null;
        }

        if (Creation is not null && Removed(Creation.Path))
        {
            Viewport.LeaveCreator();
        }

        if (Character is not null && (Removed(Character.Document.Path) || Removed(Character.Clip?.Path)
            || Removed(Character.BlendSpace?.Path) || Removed(Character.SetupPath) || Removed(ClipDock?.Compression?.Preset?.Path)
            || UsesRemovedMap(CharacterSetup)))
        {
            Viewport.LeaveCreator();
        }
    }

    /// <summary>What draws the import popup's preview: the edited game's renderer, on a layer of its own.</summary>
    private IModelPreview? CreateModelPreview()
    {
        EditorScene scene = Viewport.Scene;
        return new ModelPreview(scene, _content);
    }

    /// <summary>Shows the content file in the asset browser and opens it as a double-click would; a missing file is reported.</summary>
    public void OpenContentFile(string path)
    {
        AssetEntry? asset = Assets.Reveal(path);
        if (asset is null)
        {
            Viewport.Status = path + " is not in the content folder.";
            return;
        }

        OpenAsset(asset);
    }

    /// <summary>Opens a scene in the viewport and code in its program; the other editors come back step by step.</summary>
    private void OpenAsset(AssetEntry asset)
    {
        EditorDocument? open = Documents.Find(asset.Path);
        if (open is not null && open.IsFile)
        {
            Documents.Show(open);
            return;
        }

        if (asset.Type == AssetTypes.Scene)
        {
            _ = OpenScene(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Code)
        {
            OpenCode(asset);
            return;
        }

        if (asset.Type == AssetTypes.Environment)
        {
            OpenEnvironment(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Mood)
        {
            ShowMood(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Material)
        {
            MaterialRequested?.Invoke(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Plant)
        {
            OpenPlant(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Vehicle)
        {
            OpenVehicle(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Prop)
        {
            OpenProp(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Act)
        {
            OpenAct(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Flow)
        {
            OpenFlow(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Character)
        {
            OpenCharacter(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Clip || asset.Type == AssetTypes.BlendSpace)
        {
            OpenAnimation(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Music || asset.Type == AssetTypes.Ambience)
        {
            OpenMusic(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.AnimationSetup)
        {
            OpenSetup(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Texture)
        {
            OpenTexture(asset.Path);
            return;
        }

        if (asset.Type == AssetTypes.Data || asset.Type == AssetTypes.Sound || asset.Type == AssetTypes.Mix)
        {
            OpenData(asset.Path);
            return;
        }

        Viewport.Status = asset.Type.Name + " files have no editor yet.";
    }

    private void OpenCode(AssetEntry asset)
    {
        string fullPath = Assets.GetFullPath(asset);
        ProcessStartInfo start = new ProcessStartInfo(fullPath);
        start.UseShellExecute = true;
        try
        {
            using Process? process = Process.Start(start);
        }
        catch (Win32Exception exception)
        {
            Viewport.Status = "Can't open " + fullPath + ": " + exception.Message;
        }
    }

    /// <summary>Opens a scene in place of the open one, first asking what to do with the open scene's unsaved edits.</summary>
    private async Task OpenScene(string path)
    {
        EditorScene scene = Viewport.Scene;
        if (scene.IsUnsaved && scene.ScenePath is not null && AskUnsaved is not null)
        {
            string[] unsaved = new string[] { scene.ScenePath };
            UnsavedAssetsChoice? choice = await AskUnsaved(unsaved);
            if (choice == UnsavedAssetsChoice.Save)
            {
                if (!Viewport.SaveScene())
                {
                    return;
                }
            }
            else if (choice != UnsavedAssetsChoice.Discard)
            {
                return;
            }
        }

        Viewport.StopPlaying();
        try
        {
            Viewport.Scene.Open(path);
            Viewport.Status = "Opened " + path + ".";
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or System.Text.Json.JsonException or InvalidOperationException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
        }
    }
}
