using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
namespace WcyTea {
static class RegressionTests {
    static byte[] H(string hex){return Codec.Parse(hex,0,false);}
    static Job Sample(string alg){
        var j=new Job{Algorithm=alg,Mode="CBC",Padding="PKCS7",Key=new byte[16],IV=new byte[alg=="AES"?16:8],InputFormat=0,Text="41004200",Encode=true,BigEndian=true,Drop=7,Magic=new MagicConfig()};
        if(Catalog.IsTea(alg))j.Tea=new Options{Algorithm=alg,Mode=alg=="XXTEA"?"ECB":"CBC",Padding=alg=="XXTEA"?"None":"PKCS7",Key=j.Key,IV=j.IV,Encrypt=true,BigEndian=true,KeyBigEndian=true,Rounds=alg=="XXTEA"?0:17,Delta=0x9E3779B1,IncludeLength=alg=="XXTEA"};
        return j;
    }
    public static void Run(Action<bool,string> check){
        Action<Action,string> bad=delegate(Action action,string name){bool caught=false;try{action();}catch(ArgumentException){caught=true;}catch(FormatException){caught=true;}check(caught,name);};
        check(BitConverter.ToString(H("0x1, 0x2"))=="01-02","short separated hex preserves bytes");
        check(BitConverter.ToString(H("0x7, 0x25"))=="07-25","odd-width byte tokens");
        check(BitConverter.ToString(H("01-02"))=="01-02","hyphen byte separator");
        check(BitConverter.ToString(H("0102 0304"))=="01-02-03-04","grouped continuous hex remains supported");
        bad(delegate{H("-01");},"negative hex rejected");bad(delegate{H("01, -02");},"embedded negative hex rejected");
        bad(delegate{H("0x1g,0x2");},"bad token rejected");bad(delegate{H("0x,01");},"empty hex prefix rejected");bad(delegate{H("012");},"odd continuous hex rejected");
        foreach(string alg in new[]{"TEA","XTEA","XXTEA","RC4","AES"}){
            Job original=Sample(alg);byte[] encrypted=CryptoEngine.Run(original).Bytes;
            var task=TaskProfile.Capture(original,5);var loaded=TaskProfile.Import(task.Export());var restored=loaded.ToJob();
            check(Convert.ToBase64String(encrypted)==Convert.ToBase64String(CryptoEngine.Run(restored).Bytes),alg+" complete task encryption");
            check(loaded.OutputFormat==5&&loaded.DataBigEndian&&loaded.Drop==7,alg+" task metadata");
            restored.Encode=false;restored.Text=Codec.Format(encrypted,9,false);restored.InputFormat=9;if(restored.Tea!=null)restored.Tea.Encrypt=false;
            var decrypt=TaskProfile.Import(TaskProfile.Capture(restored,2).Export());
            check(BitConverter.ToString(CryptoEngine.Run(decrypt.ToJob()).Bytes)=="41-00-42-00",alg+" complete decrypt task");
            check(decrypt.Summary().Contains("Key"),alg+" preview");
            check(decrypt.PythonReplay().Contains("subprocess.run")&&decrypt.PythonReplay().Contains("not an independent"),alg+" explicit Python replay boundary");
        }
        var standard=Sample("AES");standard.Magic=null;var profile=TaskProfile.Capture(standard,0);
        check(TaskProfile.Import(profile.Export()).Magic==null,"standard task optional magic");
        bad(delegate{TaskProfile.Import(profile.Export().Replace("\"Version\":1","\"Version\":2"));},"future task version rejected");
        bad(delegate{TaskProfile.Import(profile.Export().Replace("\"Version\":1","\"Version\":1.5"));},"fractional task version rejected");
        bad(delegate{TaskProfile.Import(profile.Export().Replace("\"Encrypt\":true","\"Encrypt\":\"true\""));},"string task boolean rejected");
        bad(delegate{TaskProfile.Import(profile.Export().Replace("\"Drop\":7","\"Dropp\":7"));},"unknown task field rejected");
        var minimal=MagicConfig.Import("{\"Version\":1,\"Algorithm\":\"RC4\",\"Config\":{\"Rc4\":{\"Step\":3}}}","RC4");
        check(minimal.Rc4.KeyStride==1&&minimal.Rc4.OutputOffset==0,"old RC4 profiles keep defaults");
        bad(delegate{new Rc4Tweak{KeyStride=256}.Validate();},"RC4 stride bounds");bad(delegate{new Rc4Tweak{OutputOffset=-1}.Validate();},"RC4 output offset bounds");
        foreach(string alg in new[]{"TEA","XTEA","XXTEA","AES"}){
            var j=Sample(alg);j.Magic=null;j.Mode="ECB";j.Padding="Zero";j.Text=alg=="XXTEA"?"4100000000000000":"4100";
            if(j.Tea!=null){j.Tea.Mode="ECB";j.Tea.Padding="Zero";j.Tea.IncludeLength=false;}
            var cipher=CryptoEngine.Run(j).Bytes;j.Encode=false;j.Text=Codec.Format(cipher,9,false);j.InputFormat=9;j.PreserveZeroPadding=true;
            if(j.Tea!=null){j.Tea.Encrypt=false;j.Tea.PreserveZeroPadding=true;}
            byte[] raw=CryptoEngine.Run(j).Bytes;check(raw.Length==cipher.Length&&raw[0]==0x41&&raw[1]==0,alg+" retain zero padding");
            check(TaskProfile.Import(TaskProfile.Capture(j,0).Export()).PreserveZeroPadding,alg+" save zero padding policy");
        }
        var canceled=new CancellationTokenSource();canceled.Cancel();bool stopped=false;
        try{Computation.Run(Sample("RC4"),canceled.Token);}catch(OperationCanceledException){stopped=true;}check(stopped,"pre-canceled operation");canceled.Dispose();
        using(var running=new CancellationTokenSource()){
            var expensive=Sample("TEA");expensive.Magic=null;expensive.Text=new string('0',1024);expensive.Tea.Rounds=1000000;
            running.CancelAfter(20);stopped=false;var timer=Stopwatch.StartNew();
            try{Computation.Run(expensive,running.Token);}catch(OperationCanceledException){stopped=true;}
            check(stopped&&timer.ElapsedMilliseconds<3000,"cancel running TEA loop");
        }
        check(CryptoEngine.Run(Sample("RC4")).Bytes.Length==4,"cancellation context restored");
    }
}
}

