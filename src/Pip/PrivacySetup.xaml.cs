using System;
using System.Windows;

namespace Pocket;

internal partial class PrivacySetup : Window {
    readonly Usage usage;
    internal PrivacySetup(Usage usage,bool hasIdentity,bool checkUpdates){
        this.usage=usage;
        InitializeComponent();
        Icon=Logo.Source=Brand.Face;
        MaxHeight=SystemParameters.WorkArea.Height;
        MaxWidth=SystemParameters.WorkArea.Width;
        Destination.Text=$"Counts go to {usage.Host} over HTTPS. Bot-Hosting sees your IP address.";
        Share.IsEnabled=hasIdentity;
        if(!hasIdentity)NoId.Visibility=Visibility.Visible;
        AutoUpdate.IsChecked=checkUpdates;
        if(Updates.LocalBuild)UpdatePanel.Visibility=Visibility.Collapsed;
        Policy.Click+=(_,_)=>Pet.Notices(this);
        Decline.Click+=(_,_)=>DialogResult=false;
        Share.Click+=(_,_)=>DialogResult=true;
        Loaded+=(_,_)=>Decline.Focus();
    }

    internal bool Ask(Profile profile,Func<bool> saveProfile){
        // Closing the window, Escape and the default action all leave counting off.
        bool share=ShowDialog()==true&&Share.IsEnabled;
        bool saved=usage.SetEnabled(share);
        bool updates=AutoUpdate.IsChecked==true;
        if(updates==profile.CheckUpdates)return saved;
        profile.CheckUpdates=updates;
        return saveProfile()&&saved;
    }
}

sealed partial class Pet {
    internal void ReviewPrivacy(){
        if(usage?.NeedsChoice!=true)return;
        var dialog=new PrivacySetup(usage,installation!=null,p.CheckUpdates);
        if(!dialog.Ask(p,p.Save))
            MessageBox.Show("Pip couldn’t save all your choices. Check Settings and write access to %LOCALAPPDATA%\\PipFace.",
                "Pip privacy",MessageBoxButton.OK,MessageBoxImage.Warning);
        watch.Restart();
    }
}
