using System;
using System.Windows;

namespace Pocket;

sealed partial class Pet {
    internal void VoiceSettings(){
        ShowPreferences();
        if(preferences!=null)((System.Windows.Controls.RadioButton)preferences.Tabs.Children[5]).IsChecked=true;
    }
    bool replacing;

    void ResetCompanion(){
        var window=preferences;
        if(window==null)return;
        const string question="Start over with a new Pip?\n\nThis permanently erases your pilot name, Pip’s memories, settings, voice shortcuts, custom sayings and saved telemetry pairing on this Windows account, including any older Pip saves. You’ll need to pair again. Your game is unaffected.";
        if(MessageBox.Show(window,question,"Reset Pip",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(test)return;
        StopLink();
        listener?.Dispose();listener=null;talkback.Stop(true);
        if(!Profile.FreshStart(Profile.FileName)){
            ConfigureAudio();
            StartLink();
            MessageBox.Show(window,"Reset could not finish. Some saved files may have been removed. Close any program using Pip’s data and try again.","Reset Pip",MessageBoxButton.OK,MessageBoxImage.Error);
            return;
        }
        replacing=true;dirty=false;
        clock.Stop();Dismiss(true);
        window.Close();
        var fresh=new Pet(recall);
        Application.Current.MainWindow=fresh;
        fresh.Show();Close();
    }
}
