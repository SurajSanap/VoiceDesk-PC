using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public sealed partial class App
{
    string language;
    double level;
    Stopwatch recording;
    int seconds;
    long followUntil;
    bool waiting, processing;
    readonly Stopwatch elapsed = Stopwatch.StartNew();

    void SetupEngines()
    {
        bool installed = Whisper.Available;
        Label("EngineNote").Text = installed ?
            "Whisper " + Whisper.ModelName + " runs offline. English is selected for short commands. Choose Auto for mixed languages or a language hint for dictation. Wait for Listening before speaking." :
            "Windows Speech uses the en-US desktop speech pack. For multilingual dictation, install the optional Whisper pack described in docs/whisper.md and restart.";
        var list = Get<WrapPanel>("EngineList");
        string[] codes = installed ? new[] { "", "auto", "en", "hi", "mr", "ta", "te", "bn", "gu", "ur", "es", "fr", "de", "it", "ja", "zh", "ko", "pt" } : new[] { "" };
        string[] names = { "Windows Speech", "Whisper · Auto", "English", "Hindi", "Marathi", "Tamil", "Telugu", "Bengali", "Gujarati", "Urdu", "Spanish", "French", "German", "Italian", "Japanese", "Chinese", "Korean", "Portuguese" };
        language = installed ? "en" : "";
        Label("State").Text = Device();
        for (int i=0;i<codes.Length;i++)
        {
            var choice = new Button { Content=names[i], Tag=codes[i], Style=(Style)window.FindResource("Soft"), Margin=new Thickness(0,0,6,6) };
            list.Children.Add(choice);
            Choose(choice,codes[i]==language);
            choice.Click += delegate {
                language=(string)choice.Tag;
                foreach (Button b in list.Children) Choose(b,b==choice);
                Label("State").Text = Device();
                Label("EngineNote").Text = language=="" ? "Windows Speech · English command grammar. Use Dictate for free-form text." :
                    "Whisper " + Whisper.ModelName + " · " + choice.Content + ". Use the mic or Dictate. Commands support English and selected Hindi and Hinglish phrases. Wake phrase stays English.";
            };
        }
    }

    string Device() { return language=="" ? "Windows Speech" : "Whisper " + Whisper.ModelName + " · " + language.ToUpperInvariant(); }

    void WakeOptions()
    {
        if (active!=null || modal) return;
        Dialog("Listen for Hey VoiceDesk?", (language=="" ? "Here listens in this window for one minute. Say the phrase and command together or pause in between.\n\n" : "") +
            "Floating mode listens over other apps for up to five minutes. Say “Hey Voice Desk”, pause, then speak one command when the indicator changes. The wake phrase uses local English recognition. Stop with the floating button or Escape.","Float · 5 min",async () => {
            CloseDialog();
            ShowMini();
            await Capture(true,false);
        });
        Show("Here",language=="");
    }

    void Animate()
    {
        if (closed) return;
        bool moving = !On("Still") && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        bool visible = !menuOpen && !floating && page=="Assistant" && window.IsActive && window.WindowState!=WindowState.Minimized && !modal;
        beat.Interval = TimeSpan.FromMilliseconds(capturing || speaking ? 58 : visible && moving ? 130 : 300);
        if (visible && (moving || art.Active!=capturing))
        {
            art.Active = capturing;
            art.Level = moving ? level : 0;
            if (moving) art.Phase = elapsed.Elapsed.TotalSeconds * (speaking || capturing ? 1.3 : .38);
            art.InvalidateVisual();
        }
        if (!capturing || recording==null) return;
        long ms=recording.ElapsedMilliseconds;
        if (followUntil>0 && ms>=followUntil)
        {
            followUntil=0;
            waiting=true;
            Label("Headline").Text="Say Hey VoiceDesk";
        }
        string left = Math.Max(0,seconds-ms/1000) + "s";
        string state = processing ? "Transcribing locally..." : waiting ? "Hey VoiceDesk  ·  " + left :
            "Listening  ·  " + left + "  ·  " + (int)(100*level) + "%";
        Label("Mic").Text = "   ·   " + state;
        if (floating) miniStatus.Text = state;
        level *= .79;
    }

    void StartRecording(int limit, string title)
    {
        seconds=limit;
        recording=Stopwatch.StartNew();
        Label("Headline").Text=title;
        Label("Hint").Text= waiting ? "Say Hey VoiceDesk, pause, then speak" : "Speak now   ·   Esc to stop";
        if (floating) miniStatus.Text=waiting ? "Waiting for wake phrase" : "Listening...";
    }

    async Task Capture(bool wake, bool dictate, bool here=false)
    {
        if (active!=null || modal || closed) return;
        var token = Begin(language == "" ? "Preparing microphone..." : "Checking Whisper " + Whisper.ModelName + "...");
        capturing=true;
        background=wake;
        waiting=wake || here;
        followUntil=0;
        level=0;
        recording=null;
        processing=false;
        Label("Mic").Text="  ·  Mic starting";
        Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Brushes.HotPink;
        if (floating) { miniListen.Content="Stop"; miniStatus.Text="Preparing mic..."; }
        bool query=false, planLocally=false;
        bool fromMini=floating;
        try
        {
            if (wake)
            {
                StartRecording(WakeListener.SessionSeconds,"Say Hey VoiceDesk");
                bool heard = await WakeListener.WaitAsync(token);
                token.ThrowIfCancellationRequested();
                if (!heard) { Report("Wake session ended. Microphone off."); return; }
                waiting=false;
                recording=null;
                miniStatus.Text="Waking up...";
            }
            string text;
            if (language!="")
            {
                var progress = new Progress<int>(p => {
                    if (!Valid(token)) return;
                    if (p<0)
                    {
                        processing=true;
                        Label("Headline").Text="Transcribing...";
                        Label("Hint").Text="Microphone off   ·   Esc to cancel";
                        return;
                    }
                    if (recording==null) StartRecording(12,"Listening...");
                    level=Math.Max(level,p/100.0);
                });
                text=await Whisper.TranscribeAsync(language,progress,token);
            }
            else
            {
                var progress = new Progress<SoundUpdate>(u => {
                    if (!Valid(token)) return;
                    if (u.Started!=null) StartRecording(here ? 60 : 15,here ? "Say Hey VoiceDesk" : dictate ? "Dictating..." : "Listening...");
                    if (u.FollowUntil>0) { waiting=false; followUntil=u.FollowUntil; }
                    if (u.Level>=0) level=Math.Max(level,u.Level/100.0);
                    if (u.Caption!=null) Label("Headline").Text=u.Caption;
                });
                string[] names=routines==null ? null : routines.Names;
                text=await Task.Run(() => Voice.Listen(token,here,names,dictate,progress));
            }
            token.ThrowIfCancellationRequested();
            if (closed) return;
            if (String.IsNullOrWhiteSpace(text)) { Report("No clear match. Check your input level or try typing."); return; }
            if (text=="cancel" || text=="stop listening") { Report("Listening canceled."); return; }
            input.Text=text;
            Preview();
            var plan=Current();
            query=!dictate && !wake && language=="" && plan!=null && !plan.NeedsApproval;
            planLocally = !dictate && !wake && !here && !fromMini && localReady && On("AutoLocal") &&
                plan == null && Node("Clarify").Visibility != Visibility.Visible;
            if (!query && plan!=null) Report("Check the steps above. Press Enter to review.",true);
        }
        catch (OperationCanceledException) { }
        catch (InvalidDataException e) { Report(e.Message); }
        catch (Exception) { Report("Voice unavailable. Check microphone permissions, your default input and the selected speech engine."); }
        finally
        {
            capturing=background=waiting=processing=false;
            recording=null;
            level=0;
            if (!closed)
            {
                Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Brushes.Aquamarine;
                if (fromMini)
                {
                    miniListen.Content="Speak";
                    miniStatus.Text="Mic off";
                    if (!token.IsCancellationRequested && floating) Restore();
                }
                if (token.IsCancellationRequested) Report("Listening canceled.");
            }
            End();
        }
        if (query && !closed) await Review();
        else if (planLocally && !closed && window.IsActive) await AskLocal();
    }

    bool Valid(CancellationToken token)
    {
        return !closed && capturing && !token.IsCancellationRequested && active!=null && active.Token==token;
    }
}
