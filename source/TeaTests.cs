using System;
using System.IO;
using System.Text;
namespace WcyTea {
static class SelfTest {
    static int count;
    static StringBuilder log=new StringBuilder();
    static void Check(bool ok,string name) { if(!ok)throw new Exception(name); count++; }
    static void Equal(byte[] a,byte[] b,string name) { Check(Convert.ToBase64String(a)==Convert.ToBase64String(b),name); }
    static void Bad(Action action,string name) { bool failed=false; try { action(); } catch { failed=true; } Check(failed,name); }
    public static int Run(string path) {
        try {
            foreach(string alg in new string[]{"TEA","XTEA","XXTEA"}) {
                var o=new Options { Algorithm=alg,Key=new byte[16],Encrypt=true,Rounds=alg=="XXTEA"?0:32 };
                string expected=alg=="TEA"?"0A3AEA4140A9BA94":alg=="XTEA"?"D8D4E9DED91E13F7":"AB043705808C5D57";
                byte[] cipher=Engine.Run(new byte[8],o); Equal(cipher,Codec.Parse(expected,0,false),alg+" known answer");
                o.Encrypt=false; Equal(Engine.Run(cipher,o),new byte[8],alg+" known decrypt");
            }
            log.AppendLine("PASS 6 known-answer checks (TEA/XTEA/XXTEA zero vectors)");
            int vectors=0;
            string corpus=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"source","testdata","vectors.tsv");
            foreach(string line in File.ReadAllLines(corpus)) {
                if(line.StartsWith("#") || line.Length==0)continue;
                string[] c=line.Split('\t');
                var o=new Options { Algorithm=c[0],Mode=c[1],Padding=c[2],BigEndian=c[3]=="1",KeyBigEndian=c[4]=="1",IncludeLength=c[5]=="1",Rounds=Int32.Parse(c[6]),Delta=Codec.Number(c[7]),Key=Codec.Parse(c[8],0,false),IV=Codec.Parse(c[9],0,false),Encrypt=true };
                byte[] plain=Codec.Parse(c[10],0,false), cipher=Codec.Parse(c[11],0,false);
                Equal(Engine.Run(plain,o),cipher,"reference encrypt #"+vectors);
                o.Encrypt=false; Equal(Engine.Run(cipher,o),plain,"reference decrypt #"+vectors); vectors++;
            }
            log.AppendLine("PASS "+vectors+" independent C-reference cases, both encryption and decryption");
            byte[] bytes=Codec.Parse("00 01 20 5c 7f 80 fe ff",0,false);
            foreach(bool be in new bool[]{false,true}) foreach(int f in new int[]{0,1,4,5,6,7,8}) Equal(Codec.Parse(Codec.Format(bytes,f,be),f,be),bytes,"codec roundtrip "+f);
            foreach(int f in new int[]{2,3}) { byte[] b=Codec.Parse("中文 Flag{TEA_✓}",f,false); Check(Codec.Format(b,f,false)=="中文 Flag{TEA_✓}","Unicode codec "+f); }
            Equal(Codec.Parse("{0x00, 0x01, 0x20, 0x5c, 0x7f, 0x80, 0xfe, 0xff}",0,false),bytes,"hex separators");
            Equal(Codec.Parse("[-1, -2147483648, 0, 4294967295]",8,false),Codec.Parse("FFFFFFFF 00000080 00000000 FFFFFFFF",0,false),"signed words");
            Check(Codec.Number("-1640531527")==0x9E3779B9,"negative delta");
            Check(Codec.Format(Codec.Parse("A\\n\\x00\\\\",5,false),5,false)=="\\x41\\x0A\\x00\\x5C","escape parsing");
            Bad(delegate { Codec.Parse("0",0,false); },"odd hex"); Bad(delegate { Codec.Parse("GG",0,false); },"invalid hex");
            Bad(delegate { Codec.Parse("[256]",6,false); },"oversized byte"); Bad(delegate { Codec.Parse("?",1,false); },"invalid base64");
            Bad(delegate { Codec.Parse("\\q",5,false); },"invalid escape"); Bad(delegate { Codec.Number("4294967296"); },"overflow number");
            Bad(delegate { Codec.Format(new byte[]{255},2,false); },"invalid UTF8 strict"); Bad(delegate { Codec.Format(new byte[3],7,false); },"unaligned word output");
            var bad=new Options { Key=new byte[15] }; Bad(delegate { Engine.Run(new byte[8],bad); },"short key");
            bad.Key=new byte[16]; Bad(delegate { Engine.Run(new byte[7],bad); },"unaligned ciphertext");
            Bad(delegate { Engine.Run(new byte[0],bad); },"empty input");
            bad.Mode="CBC"; Bad(delegate { Engine.Run(new byte[8],bad); },"missing IV"); bad.Mode="ECB";
            bad.Rounds=0; Bad(delegate { Engine.Run(new byte[8],bad); },"TEA zero rounds");
            bad.Rounds=1000001; Bad(delegate { Engine.Run(new byte[8],bad); },"too many rounds");
            bad.Rounds=1000000; Bad(delegate { Engine.Run(new byte[808],bad); },"work limit"); bad.Rounds=32;
            bad.Algorithm="XXTEA"; bad.Rounds=0; Bad(delegate { Engine.Run(new byte[4],bad); },"XXTEA one word");
            bad.IncludeLength=true; Bad(delegate { Engine.Run(new byte[8],bad); },"invalid XXTEA length");
            bad.Padding="PKCS7"; Bad(delegate { Engine.Run(new byte[8],bad); },"length and padding conflict");
            bad=new Options { Encrypt=true, Key=new byte[16],Padding="None" }; byte[] invalid=Engine.Run(new byte[8],bad); bad.Encrypt=false; bad.Padding="PKCS7";
            Bad(delegate { Engine.Run(invalid,bad); },"invalid PKCS7");
            bad=new Options { Encrypt=true,Key=new byte[16],Padding="Zero" }; byte[] zero=Codec.Parse("4142430000000000",0,false); byte[] encrypted=Engine.Run(zero,bad); bad.Encrypt=false;
            Equal(Engine.Run(encrypted,bad),Codec.Parse("414243",0,false),"Zero removes trailing zero bytes");
            log.AppendLine("PASS codecs, Unicode, signed words, strict validation, padding and work limits");
            log.AppendLine("ALL PASS: "+count+" checks. "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            File.WriteAllText(path,log.ToString(),new UTF8Encoding(false)); return 0;
        } catch(Exception e) { File.WriteAllText(path,log+"FAIL: "+e,new UTF8Encoding(false)); return 1; }
    }
}
}
