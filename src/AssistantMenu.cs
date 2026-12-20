using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public sealed partial class App
{
    bool menuOpen;
    bool localReady;

    void SetupMenu()
    {
        Click("Menu", () => Menu(true));
        Click("CloseMenu", () => Menu(false));
        Node("Scrim").MouseLeftButtonDown += delegate { Menu(false); };
        Click("LocalAsk", async () => await AskLocal());
        Click("InstallModel", () => OfferInstall(false));
        ModelState();
    }

    void Menu(bool open)
    {
        if (open && (modal || active != null)) return;
        menuOpen = open;
        Node("Full").IsEnabled = Node("Bar").IsEnabled = !open;
        Show("Drawer", open);
        if (open) Btn("Tab"+page).Focus();
        else if (page == "Assistant") input.Focus();
        else Btn("Menu").Focus();
    }

    void ModelState()
    {
        localReady = LocalPlanner.Installed;
        Label("LocalLabel").Text = localReady ? LocalPlanner.Model : "Local AI";
        Label("ModelNote").Text = localReady ?
            "Qwen3 4B is installed. Press Enter for help with a request, then review the suggested steps. No key or network required." :
            "Download Qwen3 4B once for offline command planning without an API key. Simple commands always work without a model.";
        Show("InstallModel", !localReady);
        Show("AutoLocal", localReady);
    }

    void OfferInstall(bool planAfter)
    {
        Dialog("Download local AI?", "Download Qwen3 4B Instruct from Hugging Face and the llama.cpp CPU runtime from GitHub (2.53 GB total). Allow 3 GB of free space beside VoiceDesk. Your voice and requests stay on this PC.",
            "Download", async () => {
                CloseDialog();
                Navigate("Assistant");
                var token = Begin("Installing local AI");
                bool success = false;
                try
                {
                    var progress = new Progress<int>(percent => {
                        if (closed || active == null || active.Token != token || token.IsCancellationRequested) return;
                        Label("Hint").Text = percent < 100 ? "Downloading  ·  " + percent + "%  ·  Esc to cancel" : "Checking downloaded files…";
                    });
                    await LocalPlanner.Install(progress, token);
                    token.ThrowIfCancellationRequested();
                    if (closed) return;
                    ModelState();
                    Preview();
                    success = true;
                    Report("Local AI is ready. Ask for a task like “I want to take notes for ten minutes”.");
                }
                catch (Exception)
                {
                    Report(token.IsCancellationRequested ? "Download canceled." :
                        "Local AI setup failed. Check network access, available space and the local-ai folder. Existing packs are never overwritten.");
                }
                finally { End(); }
                if (!closed && success && planAfter) await AskLocal();
            });
    }

    async Task AskLocal()
    {
        if (active != null || modal || closed || page != "Assistant") return;
        string source = input.Text.Trim();
        if (!localReady) { OfferInstall(source.Length > 0); return; }
        if (source.Length == 0)
        {
            Example("I want to take notes for twenty minutes");
            return;
        }
        var token = Begin("Planning on this PC…");
        try
        {
            string proposed = await LocalPlanner.Suggest(source, token);
            token.ThrowIfCancellationRequested();
            if (closed || input.Text.Trim() != source) return;
            input.Text = proposed;
            Preview();
            Report("Qwen3 suggestion for “" + source + "”  ·  Check every step before review.",true);
        }
        catch (Exception error)
        {
            Report(token.IsCancellationRequested ? "Local planning canceled." :
                error is TimeoutException ? "Local planning timed out. Try a shorter request." :
                error is InvalidDataException && error.Message == "No supported local plan." ?
                    "I couldn’t match that to a supported action. Try “open sound settings” or “start a 10 minute timer”." :
                error is InvalidDataException ? error.Message :
                "Local planning failed. Check your model installation or use a supported command.",true);
        }
        finally { End(); }
    }
}
