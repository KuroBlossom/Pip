#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace Pocket;

static class InstallationChecks {
    internal static Installation Run(string dir){
        static void Verify(bool ok,string message){
            if(!ok)throw new Exception("Pip ID: "+message);
        }
        string folder=Path.Combine(dir,"id-tests-"+Guid.NewGuid().ToString("N"));
        string profile=Path.Combine(folder,"profile.json");
        var first=Installation.Open(profile)??throw new Exception("Pip ID not created");
        Verify(first.Value!=Guid.Empty&&first.Id[14]=='4'&&first.Id.Length==36,"unique format");
        Verify(!File.Exists(profile),"generation does not write the profile");
        var file=Installation.FileFor(profile);
        var bytes=File.ReadAllBytes(file);
        Verify(!Encoding.UTF8.GetString(bytes).Contains(first.Id),"stored protected");
        Verify(first.SupportText=="Pip ID  "+first.Id+Environment.NewLine+"Version  "+Updates.Current,"only support details");
        var save=new Profile();save.Current.PilotName="Sample";save.Current.Worn=Accessory.Cap;
        Verify(save.Write(profile),"existing profile write");
        Verify(!File.ReadAllText(profile).Contains(first.Id),"profile has no ID");
        Verify(Installation.Open(profile)==first,"repeat launch");
        var other=Path.Combine(folder,"second","profile.json");
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        File.Copy(profile,other);
        var second=Installation.Open(other);
        Verify(second!=null&&second.Value!=first.Value,"copying saves preserves separate IDs");
        Verify(Profile.FreshStart(profile)&&Installation.Open(profile)==first,"stable over reset");
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
            Verify(Installation.Open(profile,true)==null,"no replacement while locked");
        Verify(Installation.Open(profile)==first&&File.ReadAllBytes(file).SequenceEqual(bytes),"unchanged over writes");
        var damaged=Installation.FileFor(other);File.WriteAllBytes(damaged,new byte[]{1,2,3});
        Verify(Installation.Open(other)==null&&File.ReadAllBytes(damaged).Length==3,"no silent repair");
        var fixedId=Installation.Open(other,true);
        Verify(fixedId!=null&&fixedId!=second&&Installation.Open(other)==fixedId,"deliberate repair");
        var race=Path.Combine(folder,"race","profile.json");
        var results=new Installation?[12];
        Parallel.For(0,results.Length,i=>results[i]=Installation.Open(race));
        Verify(results[0]!=null&&results.All(x=>x==results[0]),"concurrent setup");
        return first;
    }
}
#endif
