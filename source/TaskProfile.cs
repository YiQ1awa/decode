using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace WcyTea {
public static class Computation {
    [ThreadStatic] static CancellationToken current;
    public static void Check(){current.ThrowIfCancellationRequested();}
    public static Outcome Run(Job job,CancellationToken token){var old=current;current=token;try{Check();return CryptoEngine.Run(job);}finally{current=old;}}
}

// A task records canonical bytes, not locale-dependent text or mutable UI controls.
public sealed class TaskProfile {
    public int Version {get;set;}
    public string Algorithm {get;set;}
    public bool Encrypt {get;set;}
    public string Mode {get;set;}
    public string Padding {get;set;}
    public bool DataBigEndian {get;set;}
    public bool KeyBigEndian {get;set;}
    public bool IncludeLength {get;set;}
    public bool PreserveZeroPadding {get;set;}
    public int Rounds {get;set;}
    public string Delta {get;set;}
    public int Drop {get;set;}
    public string KeyHex {get;set;}
    public string IVHex {get;set;}
    public string InputHex {get;set;}
    public int OutputFormat {get;set;}
    public MagicConfig Magic {get;set;}
    public TaskProfile(){Version=1;Mode="ECB";Padding="None";Delta="0x9E3779B9";Rounds=32;KeyHex=IVHex=InputHex="";}
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=10*1024*1024,RecursionLimit=20};}
    public static TaskProfile Capture(Job j,int outputFormat){
        byte[] input=Codec.Parse(j.Text,j.InputFormat,j.BigEndian);
        if(input.Length>CryptoEngine.MaxBytes)throw new ArgumentException("任务输入最多 4 MiB。");
        bool tea=Catalog.IsTea(j.Algorithm);
        var t=new TaskProfile{Algorithm=j.Algorithm,Encrypt=j.Encode,Mode=tea?j.Tea.Mode:j.Mode,Padding=tea?j.Tea.Padding:j.Padding,DataBigEndian=j.BigEndian,
            KeyBigEndian=tea&&j.Tea.KeyBigEndian,IncludeLength=tea&&j.Tea.IncludeLength,PreserveZeroPadding=j.PreserveZeroPadding,
            Rounds=tea?j.Tea.Rounds:32,Delta=tea?"0x"+j.Tea.Delta.ToString("X8"):"0x9E3779B9",Drop=j.Drop,OutputFormat=outputFormat,
            InputHex=Codec.Format(input,9,false),KeyHex=Codec.Format(tea?j.Tea.Key:j.Key,9,false),IVHex=Codec.Format((tea?j.Tea.IV:j.IV)??new byte[0],9,false),Magic=j.Magic==null?null:j.Magic.Clone()};
        t.ToJob();return t;
    }
    public Job ToJob(){
        if(Version!=1)throw new ArgumentException("不支持的任务版本。");
        if(!Catalog.IsTea(Algorithm)&&Algorithm!="RC4"&&Algorithm!="AES")throw new ArgumentException("未知任务算法。");
        if(OutputFormat<0||OutputFormat>=Codec.Formats.Length)throw new ArgumentException("未知输出格式。");
        if(InputHex==null||InputHex.Length>CryptoEngine.MaxBytes*2||KeyHex==null||KeyHex.Length>512||IVHex==null||IVHex.Length>32)throw new ArgumentException("任务字节字段过长或为空。");
        foreach(string hex in new[]{InputHex,KeyHex,IVHex})if(hex.Length%2!=0||!System.Text.RegularExpressions.Regex.IsMatch(hex,@"\A[0-9a-fA-F]*\z"))throw new ArgumentException("任务字节字段必须为连续、每字节两位的 Hex。");
        var key=Codec.Parse(KeyHex,9,false);var iv=Codec.Parse(IVHex,9,false);var data=Codec.Parse(InputHex,9,false);
        bool tea=Catalog.IsTea(Algorithm);
        if(tea&&key.Length!=16||Algorithm=="AES"&&key.Length!=16&&key.Length!=24&&key.Length!=32||Algorithm=="RC4"&&(key.Length<1||key.Length>256))throw new ArgumentException("任务 Key 长度无效。");
        if(Magic!=null)Magic.Validate(Algorithm);
        if(Padding!="None"&&Padding!="PKCS7"&&Padding!="Zero")throw new ArgumentException("任务填充无效。");
        if(Drop<0||Drop>10000000)throw new ArgumentException("任务 Drop-N 超出范围。");
        if(tea){if(Mode!="ECB"&&Mode!="CBC"||Algorithm=="XXTEA"&&Mode!="ECB")throw new ArgumentException("任务模式无效。");if(Rounds<0||Rounds>1000000||Algorithm!="XXTEA"&&Rounds==0)throw new ArgumentException("任务轮数无效。");}
        if(Algorithm=="AES"&&Mode!="ECB"&&Mode!="CBC"&&Mode!="CTR"&&Mode!="CFB8"&&Mode!="CFB128"&&Mode!="OFB")throw new ArgumentException("任务 AES 模式无效。");
        if(Algorithm=="AES"&&Mode!="ECB"&&Mode!="CBC"&&Padding!="None"||Algorithm=="XXTEA"&&IncludeLength&&Padding!="None")throw new ArgumentException("此模式或封装要求 None 填充。");
        if(Algorithm=="RC4"&&(long)Drop+(Magic==null?0:Magic.Rc4.ExtraDrop)>10000000)throw new ArgumentException("总 Drop-N 超出范围。");
        if(tea&&Algorithm!="XXTEA"&&Mode=="CBC"&&iv.Length!=8||Algorithm=="AES"&&Mode!="ECB"&&iv.Length!=16)throw new ArgumentException("任务 IV 长度无效。");
        var j=new Job{Algorithm=Algorithm,Encode=Encrypt,Mode=Mode,Padding=Padding,BigEndian=DataBigEndian,PreserveZeroPadding=PreserveZeroPadding,Key=key,IV=iv,Drop=Drop,Text=Codec.Format(data,9,false),InputFormat=9,Magic=Magic==null?null:Magic.Clone()};
        if(tea)j.Tea=new Options{Algorithm=Algorithm,Encrypt=Encrypt,Mode=Mode,Padding=Padding,BigEndian=DataBigEndian,KeyBigEndian=KeyBigEndian,IncludeLength=IncludeLength,PreserveZeroPadding=PreserveZeroPadding,Rounds=Rounds,Delta=Codec.Number(Delta),Key=key,IV=iv};
        return j;
    }
    public string Export(){ToJob();return Serializer().Serialize(this);}
    public static TaskProfile Import(string json){
        if(json==null||json.Length>10*1024*1024)throw new ArgumentException("任务 JSON 最大 10 MiB。");
        var serializer=Serializer();var raw=serializer.DeserializeObject(json);
        // Null is allowed only for the optional magic profile.
        var dict=raw as System.Collections.Generic.Dictionary<string,object>;
        if(dict==null)throw new ArgumentException("任务必须是 JSON 对象。");
        foreach(string field in new[]{"Version","Algorithm","Encrypt","Mode","Padding","InputHex","KeyHex","OutputFormat"})if(!dict.ContainsKey(field))throw new ArgumentException("任务缺少字段："+field);
        if(dict.ContainsKey("Magic")&&dict["Magic"]==null)dict.Remove("Magic");
        MagicConfig.CheckFields(dict,typeof(TaskProfile),"task");
        var result=serializer.Deserialize<TaskProfile>(json);result.ToJob();return result;
    }
    public string Summary(){var j=ToJob();int bytes=InputHex.Length/2;var b=new StringBuilder();
        b.AppendLine(Algorithm+" / "+(Encrypt?"加密":"解密")+" / "+Mode+" / "+Padding);
        b.AppendLine("输入 "+bytes+" 字节；Key "+KeyHex.Length/2+" 字节；IV "+IVHex.Length/2+" 字节");
        b.AppendLine("实际输入 Hex："+InputHex.Substring(0,Math.Min(128,InputHex.Length))+(InputHex.Length>128?"…":""));
        b.AppendLine("解析 Key Hex（变换前）："+KeyHex);b.AppendLine("实际 IV Hex："+IVHex);
        if(Magic!=null)b.AppendLine("内核 Key Hex："+Codec.Format(Magic.Key.Apply(Catalog.IsTea(Algorithm)?j.Tea.Key:j.Key,false),9,false));
        if(Catalog.IsTea(Algorithm)){int n=bytes;if(Encrypt){if(Algorithm=="XXTEA"&&IncludeLength)n=((n+3)/4)*4+4;else if(Padding=="PKCS7")n+=(Algorithm=="XXTEA"?4:8)-n%(Algorithm=="XXTEA"?4:8);else if(Padding=="Zero")n=(n+(Algorithm=="XXTEA"?3:7))/(Algorithm=="XXTEA"?4:8)*(Algorithm=="XXTEA"?4:8);}int effective=Rounds==0?(n>=8?6+52/(n/4):0):Rounds;b.AppendLine("有效循环数："+effective+"；Delta："+Delta+"；数据大端："+DataBigEndian+"；Key 大端："+KeyBigEndian);}
        if(Algorithm=="AES")b.AppendLine("有效 AES 轮数："+(Magic!=null&&Magic.Aes.Rounds!=0?Magic.Aes.Rounds:KeyHex.Length/8+6));
        if(Algorithm=="RC4")b.AppendLine("总 Drop-N："+((long)Drop+(Magic==null?0:Magic.Rc4.ExtraDrop)));
        if(Magic!=null)b.AppendLine("已启用魔改：Key 预览为变换前字节；完整变换规则保存在任务 JSON。");
        if(Padding=="Zero")b.AppendLine(PreserveZeroPadding?"解密保留全部零填充。":"解密会删除所有尾部零字节，包括原文末尾的零。");
        return b.ToString();
    }
    public string PythonReplay(){string payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(Export()));return
        "# -*- coding: utf-8 -*-\n# decode 3.1 task replay. Contains Key and input bytes.\n# Uses the decode engine; this is not an independent Python cipher implementation.\n"+
        "import argparse, base64, pathlib, subprocess, tempfile\n\np = argparse.ArgumentParser()\np.add_argument('--exe', default=str(pathlib.Path(__file__).resolve().with_name('decode.exe')))\np.add_argument('--out', default='result.bin')\na = p.parse_args()\n"+
        "with tempfile.TemporaryDirectory(prefix='decode-') as folder:\n    task = pathlib.Path(folder) / 'task.json'\n    task.write_bytes(base64.b64decode('"+payload+"'))\n    subprocess.run([str(pathlib.Path(a.exe).resolve()), '--task', str(task), str(pathlib.Path(a.out).resolve())], check=True)\nprint('Saved:', a.out)\n";
    }
}
}
