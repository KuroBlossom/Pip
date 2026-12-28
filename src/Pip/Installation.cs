using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Threading.Tasks;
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

internal sealed partial class CommunityClient {
    // One explicit request. Never put a persistent ID in default headers, activity or visit requests.
    internal async Task<string> Register(Installation installation){
        if(BadConfig)return "Check CommunityServer.txt and restart Pip.";
        try{
            var origin=configured??DefaultServer;
            using var reply=await http.PostAsJsonAsync(new Uri(origin,"v1/activations"),
                new {id=installation.Id,version=Updates.Current},Json);
            if(reply.StatusCode==HttpStatusCode.Unauthorized)return "Check the Community access code.";
            if(reply.StatusCode==HttpStatusCode.NotFound)return "This server needs the Pip ID update.";
            if(reply.StatusCode==HttpStatusCode.NoContent)return Local?"Registered in the local database.":"Registered with "+Host;
        }catch(Exception ex)when(ex is HttpRequestException or OperationCanceledException or ObjectDisposedException){}
        return Local?"Start the local Community server and try again.":"Couldn’t confirm registration. Your ID is unchanged.";
    }
}

internal partial class Preferences {
    internal void SetUpIdentity(Installation? identity,CommunityClient server,Func<Installation?> repair){
        void RefreshID(){
            IdentityText.Text=identity?.Id??"Pip couldn’t read its local ID.";
            CopyId.IsEnabled=CopySupport.IsEnabled=identity!=null;
            RegisterId.Content=identity==null?"Repair…":"Register…";
            RegisterId.IsEnabled=identity==null||!server.BadConfig;
            RegisterId.ToolTip=identity==null?"Recover an unreadable ID":server.BadConfig?
                "Check CommunityServer.txt and restart Pip.":"Optional registration with "+server.Host;
        }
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
        RegisterId.Click+=async (_,_)=>{
            if(identity==null){
                if(MessageBox.Show(this,"Retry reading Pip’s ID? If the saved ID is damaged or belongs to another PC, Pip will keep a backup and create a new ID. Your memories won’t change.",
                    "Repair Pip ID",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                identity=repair();RefreshID();
                IdentityState.Text=identity==null?"Check write access to the PipFace folder.":"Pip ID is ready.";
                return;
            }
            string where=server.Local?"the local Community database on this PC":server.Host;
            string consent="Register this Pip ID and app version with "+where+"?\n\n"+
                "This saves the ID, version and registration day for support and installation counts. It sends no check-ins, pilot name or game data."+
                (server.Local?"":" The host can see your network address.")+
                "\n\nRegistration is optional. Reset Pip won’t remove the database entry.";
            if(MessageBox.Show(this,consent,"Register Pip ID",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            RegisterId.IsEnabled=false;
            IdentityState.Text="Registering…";
            try{IdentityState.Text=await server.Register(identity);}
            finally{RegisterId.IsEnabled=true;}
        };
        RefreshID();
    }
}
