using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows;

namespace Pocket;

// The ID is a support reference, never a password or proof of ownership.
// It lives outside the companion save so importing or resetting a profile cannot transfer it.
internal sealed record Installation(Guid Value) {
    public string Id=>Value.ToString("D");
    public string SupportText=>"Pip ID  "+Id+Environment.NewLine+"Version  "+Updates.Current;
    internal static string FileFor(string profile)=>Path.Combine(Path.GetDirectoryName(profile)!,"installation.bin");
    static readonly object Gate=new();
    internal static Installation? Open(string profile,bool repair=false){
        lock(Gate)return LoadOrCreate(profile,repair);
    }
    static Installation? LoadOrCreate(string profile,bool repair){
        string file=FileFor(profile);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            try{
                return Read(file);
            }catch(FileNotFoundException){ /* First launch on this Windows account. */ }
            catch(Exception ex)when(repair&&ex is CryptographicException or InvalidDataException){
                // Only explicitly replace an unreadable record. Never overwrite a locked file.
                File.Move(file,file+".unreadable-"+Guid.NewGuid().ToString("N"));
            }
            var fresh=new Installation(Guid.NewGuid());
            byte[] data=ProtectedData.Protect(fresh.Value.ToByteArray(),null,DataProtectionScope.CurrentUser);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    stream.Write(data);stream.Flush(true);
                }
                try{File.Move(temp,file);}
                catch(Exception ex)when((ex is IOException or UnauthorizedAccessException)&&File.Exists(file)){
                    return Read(file);
                }
                return fresh;
            }finally{try{File.Delete(temp);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}}
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or CryptographicException or InvalidDataException){
            // Keep the face, local save and pairing usable without issuing a new ID each run.
            return null;
        }
    }
    static Installation Read(string file){
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length is <=0 or >8192)throw new InvalidDataException();
        var data=new byte[(int)input.Length];input.ReadExactly(data);
        var raw=ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser);
        if(raw.Length!=16||new Guid(raw)==Guid.Empty)throw new InvalidDataException();
        return new Installation(new Guid(raw));
    }
}

internal partial class Preferences {
    internal void SetUpIdentity(Installation? identity,Usage? usage,Func<Installation?> repair){
        void RefreshID(){
            IdentityText.Text=identity?.Id??"Pip couldn’t read its local ID.";
            CopyId.IsEnabled=CopySupport.IsEnabled=identity!=null;
            RepairId.Visibility=identity==null?Visibility.Visible:Visibility.Collapsed;
            CountUsage.IsEnabled=usage!=null&&identity!=null;
            CountUsage.IsChecked=usage?.Enabled==true;
            CountUsage.ToolTip=usage==null?"No usage service configured.":$"Applies immediately. Send only Pip ID and version to {usage.Host} once per active day. No game data.";
            IdentityState.Text=usage==null?"Counts are offline in this build.":usage.Enabled?"Random ID and version once per active day.":"Usage sharing is off.";
        }
        CountUsage.Click+=(_,_)=>{
            if(usage==null)return;
            bool saved=usage.SetEnabled(CountUsage.IsChecked==true);
            RefreshID();
            if(!saved)IdentityState.Text="Couldn’t save. Sharing is off for this session. Check again next time.";
        };
        void Copy(string? text){
            if(text==null)return;
            try{
                Clipboard.SetText(text);
                IdentityState.Text=text==identity?.Id?"Pip ID copied.":"Pip ID and version copied.";
            }catch(System.Runtime.InteropServices.ExternalException){
                IdentityState.Text="Clipboard busy. Try again.";
            }
        }
        CopyId.Click+=(_,_)=>Copy(identity?.Id);
        CopySupport.Click+=(_,_)=>Copy(identity?.SupportText);
        RepairId.Click+= (_,_)=>{
            if(identity==null){
                if(MessageBox.Show(this,"Retry reading Pip’s ID? If the saved ID is damaged or belongs to another PC, Pip will keep a backup and create a new ID. Your memories won’t change.",
                    "Repair Pip ID",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                identity=repair();if(identity!=null)usage?.Repaired();RefreshID();
                IdentityState.Text=identity==null?"Check write access to the PipFace folder.":"Pip ID is ready.";
            }
        };
        RefreshID();
    }
}
