using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public sealed partial class App
{
    void ClearHistory()
    {
        var list = Get<StackPanel>("History");
        list.Children.Clear();
        list.Children.Add(new TextBlock { Text = "No completed actions in this session.", Foreground=Brushes.LightGray });
        Btn("Clear").IsEnabled = false;
    }

    void AddHistory(string outcome)
    {
        var list = Get<StackPanel>("History");
        if (!Btn("Clear").IsEnabled) list.Children.Clear();
        Btn("Clear").IsEnabled = true;
        if (list.Children.Count >= 30) list.Children.RemoveAt(29);
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = DateTime.Now.ToString("T"), Foreground=Brushes.LightSteelBlue, FontSize=12 });
        body.Children.Add(new TextBlock { Text=outcome, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,6,0,0) });
        list.Children.Insert(0,new Border { Style=(Style)window.FindResource("Card"), Child=body, Margin=new Thickness(0,0,0,10) });
    }

    void SetupRoutines()
    {
        var steps = Get<TextBox>("Steps");
        Label("StepSummary").Text = "Try “open notepad then start a 25 minute timer”.";
        steps.TextChanged += delegate {
            var plan = Plan.Parse(Language.Normalize(steps.Text));
            Label("StepSummary").Text = plan == null ? "Try “open notepad then start a 25 minute timer”." : plan.Preview;
            Btn("LoadRoutine").IsEnabled = plan != null;
            Btn("SaveRoutine").IsEnabled = plan != null && routines != null;
        };
        Btn("SaveRoutine").IsEnabled = Btn("LoadRoutine").IsEnabled = false;
        Click("LoadRoutine", () => { Navigate("Assistant"); Example(steps.Text); });
        try
        {
            routines = new Routines(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "VoiceDesk", "routines.txt"));
            Populate();
            Click("SaveRoutine", () => Edit(false));
            Click("RemoveRoutine", () => Edit(true));
        }
        catch (Exception)
        {
            Btn("RemoveRoutine").IsEnabled = false;
            Label("RoutineMessage").Text = "Check your local routines file. Changes are disabled.";
        }
    }

    void Populate()
    {
        var list = Get<StackPanel>("Saved");
        list.Children.Clear();
        if (routines.Names.Length==0) list.Children.Add(new TextBlock { Text="Your saved routines will appear here.", Foreground=Brushes.LightGray });
        foreach (string name in routines.Names)
        {
            var row = new Button { Style=(Style)window.FindResource("Soft"), Margin=new Thickness(0,0,0,8),
                Content=new TextBlock { Text=name+"     /     "+routines.Get(name), TextWrapping=TextWrapping.Wrap },
                HorizontalContentAlignment=HorizontalAlignment.Left };
            row.Click += delegate {
                Get<TextBox>("RoutineName").Text=name;
                Get<TextBox>("Steps").Text=routines.Get(name);
                Label("RoutineMessage").Text="";
                Get<ScrollViewer>("Scroll").ScrollToTop();
            };
            list.Children.Add(row);
        }
    }

    void Edit(bool delete)
    {
        string name = Get<TextBox>("RoutineName").Text.Trim().ToLowerInvariant();
        string old = routines.Get(name);
        string body = delete ? null : Language.Normalize(Get<TextBox>("Steps").Text.Trim());
        var message = Label("RoutineMessage");
        if (delete && old == null) { message.Text="Select a saved routine first."; return; }
        Action apply = () => {
            try
            {
                routines.Change(name,body);
                if (delete) Get<TextBox>("RoutineName").Clear();
                message.Text = delete ? "Routine deleted." : "Saved. Say or type “run " + name + "”.";
                Populate();
            }
            catch (ArgumentException e) { message.Text=e.Message; }
            catch (Exception) { message.Text="Could not save routine. Check local storage."; }
        };
        if (old==null) { apply(); return; }
        Dialog((delete ? "Delete " : "Replace ") + name + "?",old,delete ? "Delete" : "Replace", () => {
            CloseDialog(); apply(); return System.Threading.Tasks.Task.FromResult(true);
        });
    }
}
