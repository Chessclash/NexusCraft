using System;
using System.IO;
using System.Linq;
namespace NexusCraft {
  class TestCore {
    static void Check(bool value,string label) { if(!value)throw new Exception(label);Console.WriteLine("OK "+label); }
    static void Main(){
      string dir=Path.Combine(Path.GetTempPath(),"nexus-test-"+Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(dir);
      try {
        Check(Core.Players(dir).Count==0,"no local account");
        File.WriteAllText(Path.Combine(dir,"accounts.json"),"{\"formatVersion\":3,\"accounts\":[{\"type\":\"MSA\",\"profile\":{\"name\":\"Miner_123\"},\"entitlement\":{\"canPlayMinecraft\":true,\"ownsMinecraft\":true},\"unknown\":{\"test\":\"fixture\"}},{\"type\":\"Offline\",\"profile\":{\"name\":\"OfflineUser\"},\"entitlement\":{\"canPlayMinecraft\":true}},{\"type\":\"MSA\",\"profile\":{\"name\":\"NoGame\"},\"entitlement\":{\"canPlayMinecraft\":false}},{\"type\":\"MSA\",\"profile\":{\"name\":\"Invalid Name\"},\"entitlement\":{\"canPlayMinecraft\":true}}]}");
        Check(Core.Players(dir).SequenceEqual(new[]{"Miner_123"}),"only entitled Microsoft account with valid profile");
        string instRoot=Path.Combine(dir,"custom-instances"); Directory.CreateDirectory(instRoot);
        File.WriteAllText(Path.Combine(dir,"prismlauncher.cfg"),"[General]\nInstanceDir=custom-instances\n");
        string inst=Path.Combine(instRoot,"Fabric test");Directory.CreateDirectory(inst);
        File.WriteAllText(Path.Combine(inst,"instance.cfg"),"name=Mein Testprofil\n");
        File.WriteAllText(Path.Combine(inst,"mmc-pack.json"),"{\"components\":[{\"uid\":\"net.minecraft\",\"version\":\"1.21.1\"},{\"uid\":\"net.fabricmc.fabric-loader\",\"version\":\"0.16.0\"}]}");
        Directory.CreateDirectory(Path.Combine(instRoot,"Broken"));
        var actual=Core.Instances(dir);
        Check(actual.Count==1 && actual[0].Name=="Mein Testprofil"&&actual[0].Version=="1.21.1"&&actual[0].Loader=="Fabric","discover actual instance and custom folder");
        var fake=Path.Combine(dir,"prismlauncher.exe"); File.WriteAllText(fake,"fixture; never executed");
        var info=Core.StartInfo(fake,dir,"Fabric test","Miner_123");
        Check(info.FileName==fake&&!info.UseShellExecute&&info.Arguments.Contains("--launch \"Fabric test\" --profile \"Miner_123\""),"correct launch arguments; no shell");
        bool blocked=false;try{Core.StartInfo(fake,dir,"Fabric test","OfflineUser");}catch(InvalidOperationException){blocked=true;}
        Check(blocked,"offline account blocked");
        blocked=false;try{Core.StartInfo(fake,dir,"Missing","Miner_123");}catch(InvalidOperationException){blocked=true;}
        Check(blocked,"missing instance blocked");
        Check(Core.Arg("C:\\folder\\")=="\"C:\\folder\\\\\"","trailing backslash escaped");
        File.WriteAllText(Path.Combine(dir,"export.json"),"{\"profiles\":[{\"name\":\"Mein Testprofil\",\"version\":\"1.21.1\",\"loader\":\"Fabric\",\"planned\":[\"sodium\"]}]}");
        Check(Core.Read<WebData>(Path.Combine(dir,"export.json")).Profiles[0].Loader=="Fabric","web plan import");
      } finally {Directory.Delete(dir,true);}
    }
  }
}
