using System;
using System.Security.Cryptography;
namespace WcyTea {
// Column-major AES state and key expansion from FIPS197. Only explicitly
// configured operations are changed; inverse operations are derived exactly.
public sealed class CustomAes {
    public static readonly byte[] StandardSBox=MakeSBox();
    static readonly byte[,] Product=MakeProducts();
    readonly byte[] sbox,inverse,expanded;
    readonly int[] shifts;
    readonly int rounds;
    readonly bool noMix,finalMix;
    public CustomAes(byte[] key,AesTweak settings) {
        settings.Validate();if(key.Length!=16&&key.Length!=24&&key.Length!=32)throw new ArgumentException("AES Key 必须是 16/24/32 字节。");
        rounds=settings.Rounds==0?key.Length/4+6:settings.Rounds;shifts=settings.Shifts();noMix=settings.NoMixColumns;finalMix=settings.FinalMix;
        sbox=String.IsNullOrWhiteSpace(settings.SBoxHex)?(byte[])StandardSBox.Clone():MagicConfig.Permutation(settings.SBoxHex,"AES S-box");
        inverse=new byte[256];for(int i=0;i<256;i++)inverse[sbox[i]]=(byte)i;
        expanded=new byte[16*(rounds+1)];Buffer.BlockCopy(key,0,expanded,0,key.Length);byte[] keyBox=settings.CustomKeySBox?sbox:StandardSBox;byte rc=(byte)settings.RconStart;
        for(int p=key.Length;p<expanded.Length;p+=4){byte[] t=new byte[4];Buffer.BlockCopy(expanded,p-4,t,0,4);if(p%key.Length==0){byte first=t[0];t[0]=(byte)(keyBox[t[1]]^rc);t[1]=keyBox[t[2]];t[2]=keyBox[t[3]];t[3]=keyBox[first];rc=Multiply(rc,2);}else if(key.Length==32&&p%key.Length==16)for(int i=0;i<4;i++)t[i]=keyBox[t[i]];for(int i=0;i<4;i++)expanded[p+i]=(byte)(expanded[p-key.Length+i]^t[i]);}
    }
    public void Encrypt(byte[] input,int offset,byte[] output,int outOffset){byte[] state=new byte[16];Buffer.BlockCopy(input,offset,state,0,16);AddKey(state,0);for(int r=1;r<=rounds;r++){Sub(state,sbox);Shift(state,false);if(!noMix&&(r<rounds||finalMix))Mix(state,false);AddKey(state,r);}Buffer.BlockCopy(state,0,output,outOffset,16);}
    public void Decrypt(byte[] input,int offset,byte[] output,int outOffset){byte[] state=new byte[16];Buffer.BlockCopy(input,offset,state,0,16);for(int r=rounds;r>=1;r--){AddKey(state,r);if(!noMix&&(r<rounds||finalMix))Mix(state,true);Shift(state,true);Sub(state,inverse);}AddKey(state,0);Buffer.BlockCopy(state,0,output,outOffset,16);}
    void AddKey(byte[] s,int r){for(int i=0;i<16;i++)s[i]^=expanded[r*16+i];}
    static void Sub(byte[] s,byte[] table){for(int i=0;i<16;i++)s[i]=table[s[i]];}
    void Shift(byte[] s,bool inverseShift){byte[] copy=(byte[])s.Clone();for(int row=0;row<4;row++)for(int col=0;col<4;col++){int src=(col+(inverseShift?4-shifts[row]:shifts[row]))%4;s[4*col+row]=copy[4*src+row];}}
    static void Mix(byte[] s,bool inverseMix){for(int p=0;p<16;p+=4){byte a=s[p],b=s[p+1],c=s[p+2],d=s[p+3];if(!inverseMix){s[p]=(byte)(Product[2,a]^Product[3,b]^c^d);s[p+1]=(byte)(a^Product[2,b]^Product[3,c]^d);s[p+2]=(byte)(a^b^Product[2,c]^Product[3,d]);s[p+3]=(byte)(Product[3,a]^b^c^Product[2,d]);}else{s[p]=(byte)(Product[14,a]^Product[11,b]^Product[13,c]^Product[9,d]);s[p+1]=(byte)(Product[9,a]^Product[14,b]^Product[11,c]^Product[13,d]);s[p+2]=(byte)(Product[13,a]^Product[9,b]^Product[14,c]^Product[11,d]);s[p+3]=(byte)(Product[11,a]^Product[13,b]^Product[9,c]^Product[14,d]);}}}
    static byte Multiply(byte a,byte b){int p=0,x=a,y=b;for(int i=0;i<8;i++){if((y&1)!=0)p^=x;x=((x<<1)^((x&128)!=0?0x11b:0))&255;y>>=1;}return (byte)p;}
    static byte[,] MakeProducts(){var t=new byte[16,256];for(int n=0;n<16;n++)for(int i=0;i<256;i++)t[n,i]=Multiply((byte)n,(byte)i);return t;}
    static byte[] MakeSBox(){var box=new byte[256];for(int n=0;n<256;n++){byte value=1,b=(byte)n;int power=254;if(n==0)value=0;else while(power>0){if((power&1)!=0)value=Multiply(value,b);b=Multiply(b,b);power>>=1;}int s=value;for(int r=1;r<=4;r++)s^=((value<<r)|(value>>(8-r)))&255;box[n]=(byte)(s^0x63);}return box;}
}
sealed class AesPrimitive : IDisposable {
    Aes native;ICryptoTransform encrypt,decrypt;CustomAes custom;
    public AesPrimitive(byte[] key,AesTweak tweak){if(tweak!=null)custom=new CustomAes(key,tweak);else{native=Aes.Create();native.Key=key;native.Mode=CipherMode.ECB;native.Padding=PaddingMode.None;encrypt=native.CreateEncryptor();decrypt=native.CreateDecryptor();}}
    public void Encrypt(byte[] a,int p,byte[] b,int q){if(custom!=null)custom.Encrypt(a,p,b,q);else encrypt.TransformBlock(a,p,16,b,q);}
    public void Decrypt(byte[] a,int p,byte[] b,int q){if(custom!=null)custom.Decrypt(a,p,b,q);else decrypt.TransformBlock(a,p,16,b,q);}
    public void Dispose(){if(encrypt!=null)encrypt.Dispose();if(decrypt!=null)decrypt.Dispose();if(native!=null)native.Dispose();}
}
}
