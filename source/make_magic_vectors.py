"""Independent Python reference fixtures for the explicitly specified variants.
Only standard-library Python is needed. Standard AES/RC4 fixtures additionally
come from PyCryptodome; the software AES also checks those unmodified vectors.
"""
from pathlib import Path
import random
import struct
import json
import base64
import copy

HERE = Path(__file__).resolve().parent
RNG = random.Random(0x5743594D41474943)
M = 0xffffffff

def gf(a, b):
    result = 0
    while b:
        if b & 1:
            result ^= a
        a = (a << 1) ^ (0x11b if a & 128 else 0)
        b >>= 1
    return result

def sbox():
    result = []
    for n in range(256):
        inv = 0 if not n else next(i for i in range(1, 256) if gf(n, i) == 1)
        result.append(inv ^ sum_rotate(inv) ^ 0x63)
    return result

def sum_rotate(n):
    value = 0
    for shift in (1, 2, 3, 4):
        value ^= ((n << shift) | (n >> (8 - shift))) & 255
    return value

SBOX = sbox()
assert SBOX[:4] == [0x63,0x7c,0x77,0x7b]

def config():
    byte = dict(XorHex='',Add=0,Rotate=0,SwapBytes=0,Reverse=False)
    return dict(Plain=byte.copy(), Cipher=byte.copy(), Key=byte.copy(),
        Tea=dict(Left=4,Right=5,InitialSum='0x00000000',KeyOrder='0,1,2,3',ReverseWords=False,XorUpdate=False,IndexShift=11,ZRight=5,YLeft=2,YRight=3,ZLeft=4,EShift=2),
        Rc4=dict(SBoxHex='',ReverseS=False,KsaRounds=1,KsaJ=0,KsaAdd=0,KeyOffset=0,KeyStride=1,OutputOffset=0,InitialI=0,InitialJ=0,Step=1,PrgaAdd=0,SwapBeforeOutput=True,ExtraDrop=0),
        Aes=dict(Rounds=0,SBoxHex='',CustomKeySBox=True,RowShifts='0,1,2,3',NoMixColumns=False,FinalMix=False,RconStart=1,CounterOffset=0,CounterBytes=16,CounterLittleEndian=False))

def random_bytes(n):
    return bytes(RNG.randrange(256) for _ in range(n))

def transform(data, t):
    mask = bytes.fromhex(t['XorHex'])
    values = []
    for i, b in enumerate(data):
        b ^= mask[i % len(mask)] if mask else 0
        b = (b + t['Add']) % 256
        r = t['Rotate']
        b = ((b << r) | (b >> (8-r))) & 255 if r else b
        values.append(b)
    out = bytes(values)
    w = t['SwapBytes']
    if w:
        assert len(out) % w == 0
        out = b''.join(out[i:i+w][::-1] for i in range(0, len(out), w))
    return out[::-1] if t['Reverse'] else out

def padding(data, n, name):
    if name == 'PKCS7':
        count = n - len(data) % n
        return data + bytes([count]) * count
    if name == 'Zero':
        return data + bytes(-len(data) % n)
    assert len(data) % n == 0
    return data

def tea_words(words, key, rounds, delta, alg, t):
    key = [key[int(i)] for i in t['KeyOrder'].split(',')]
    value = int(t['InitialSum'], 0)
    def update(a,b):
        return ((a ^ b) if t['XorUpdate'] else (a+b)) & M
    if alg != 'XXTEA':
        a, b = words
        for _ in range(rounds):
            if alg == 'TEA':
                value = (value + delta) & M
                a = update(a, ((b << t['Left']) + key[0]) ^ (b+value) ^ ((b >> t['Right']) + key[1]))
                b = update(b, ((a << t['Left']) + key[2]) ^ (a+value) ^ ((a >> t['Right']) + key[3]))
            else:
                a = update(a, (((b << t['Left']) ^ (b >> t['Right'])) + b) ^ (value+key[value & 3]))
                value = (value + delta) & M
                b = update(b, (((a << t['Left']) ^ (a >> t['Right'])) + a) ^ (value+key[(value >> t['IndexShift']) & 3]))
        words = [a, b]
    else:
        words = list(words)
        n = len(words)
        z = words[-1]
        for _ in range(rounds or (6 + 52//n)):
            value = (value + delta) & M
            e = (value >> t['EShift']) & 3
            for p in range(n):
                y = words[(p+1) % n]
                mix = (((z >> t['ZRight']) ^ (y << t['YLeft'])) + ((y >> t['YRight']) ^ (z << t['ZLeft']))) ^ ((value ^ y) + (key[(p & 3) ^ e] ^ z))
                words[p] = update(words[p], mix)
                z = words[p]
    return words[::-1] if t['ReverseWords'] else words

def rc4(data, key, drop, t):
    s = list(bytes.fromhex(t['SBoxHex'])) if t['SBoxHex'] else list(range(256))
    if t['ReverseS']:
        s.reverse()
    j = t['KsaJ']
    for _ in range(t['KsaRounds']):
        for i in range(256):
            j = (j+s[i]+key[(i*t.get('KeyStride',1)+t['KeyOffset']) % len(key)]+t['KsaAdd']) % 256
            s[i],s[j] = s[j],s[i]
    i,j = t['InitialI'],t['InitialJ']
    stream = bytearray()
    skip = drop + t['ExtraDrop']
    for n in range(skip + len(data)):
        i = (i+t['Step']) % 256
        j = (j+s[i]+t['PrgaAdd']) % 256
        if t['SwapBeforeOutput']:
            s[i],s[j] = s[j],s[i]
        k = s[(s[i]+s[j]+t.get('OutputOffset',0)) % 256]
        if not t['SwapBeforeOutput']:
            s[i],s[j] = s[j],s[i]
        if n >= skip:
            stream.append(k)
    return bytes(a ^ b for a,b in zip(data,stream))

def aes_function(key, t):
    rounds = t['Rounds'] or (len(key)//4+6)
    sb = list(bytes.fromhex(t['SBoxHex'])) if t['SBoxHex'] else SBOX
    kb = sb if t['CustomKeySBox'] else SBOX
    shifts = [int(n) for n in t['RowShifts'].split(',')]
    nk = len(key)//4
    w = list(struct.unpack('>'+str(nk)+'I',key))
    rc = t['RconStart']
    def subword(word):
        return int.from_bytes(bytes(kb[n] for n in word.to_bytes(4,'big')),'big')
    while len(w) < 4*(rounds+1):
        i = len(w)
        temp = w[-1]
        if i % nk == 0:
            temp = subword(((temp << 8) | (temp >> 24)) & M) ^ (rc << 24)
            rc = gf(rc,2)
        elif nk == 8 and i % nk == 4:
            temp = subword(temp)
        w.append(w[i-nk] ^ temp)
    def enc(block):
        state = [list(block[row::4]) for row in range(4)]
        def add(round_index):
            for col in range(4):
                word = w[round_index*4+col].to_bytes(4,'big')
                for row in range(4):
                    state[row][col] ^= word[row]
        add(0)
        for r in range(1,rounds+1):
            for row in range(4):
                state[row] = [sb[n] for n in state[row]]
                n = shifts[row]
                state[row] = state[row][n:] + state[row][:n]
            if not t['NoMixColumns'] and (r < rounds or t['FinalMix']):
                matrix = [[2,3,1,1],[1,2,3,1],[1,1,2,3],[3,1,1,2]]
                old = copy.deepcopy(state)
                for row in range(4):
                    for col in range(4):
                        state[row][col] = 0
                        for k in range(4):
                            state[row][col] ^= gf(old[k][col],matrix[row][k])
            add(r)
        return bytes(state[row][col] for col in range(4) for row in range(4))
    return enc

def encrypt(case):
    alg,mode,pad,q,delta,be,kbe,length,drop,key,iv,plain,c = case
    key = transform(key,c['Key'])
    body = transform(plain,c['Plain'])
    order = '>' if be else '<'
    if alg == 'RC4':
        out = rc4(body,key,drop,c['Rc4'])
    elif alg == 'XXTEA':
        if length:
            body += bytes(-len(body) % 4) + struct.pack(order+'I',len(body))
        else:
            body = padding(body,4,pad)
        n = len(body)//4
        words = tea_words(struct.unpack(order+str(n)+'I',body),struct.unpack(('>' if kbe else '<')+'4I',key),q,delta,alg,c['Tea'])
        out = struct.pack(order+str(n)+'I',*words)
    else:
        block = 16 if alg == 'AES' else 8
        if alg == 'AES':
            enc = aes_function(key,c['Aes'])
        else:
            k = struct.unpack(('>' if kbe else '<')+'4I',key)
            def enc(b):
                return struct.pack(order+'2I',*tea_words(struct.unpack(order+'2I',b),k,q,delta,alg,c['Tea']))
        if mode in ('ECB','CBC'):
            body = padding(body,block,pad)
        chain = iv
        out = bytearray()
        seg = 1 if mode == 'CFB8' else block
        for p in range(0,len(body),seg):
            part = body[p:p+seg]
            if mode == 'ECB':
                output = enc(part)
            elif mode == 'CBC':
                output = enc(bytes(a ^ b for a,b in zip(part,chain)))
                chain = output
            else:
                mask = enc(chain)
                output = bytes(a ^ b for a,b in zip(part,mask))
                if mode == 'CTR':
                    t=c['Aes'];offset=t['CounterOffset'];n=t['CounterBytes'];endian='little' if t['CounterLittleEndian'] else 'big'
                    count = int.from_bytes(chain[offset:offset+n],endian)+1
                    assert count < 256**n
                    chain = chain[:offset]+count.to_bytes(n,endian)+chain[offset+n:]
                elif mode == 'OFB':
                    chain = mask
                else:
                    chain = chain[len(output):]+output
            out.extend(output)
        out = bytes(out)
    return transform(out,c['Cipher'])

lines = ['# alg mode pad rounds delta dataBE keyBE length drop keyHex ivHex plainHex cipherHex profileBase64']
examples=[]
def append(case,example=False):
    alg,mode,pad,q,delta,be,kbe,length,drop,key,iv,plain,c = case
    profile=dict(Version=1,Algorithm=alg,Config=c)
    cipher = encrypt(case)
    row=[alg,mode,pad,q,hex(delta),int(be),int(kbe),int(length),drop,key.hex(),iv.hex(),plain.hex(),cipher.hex(),base64.b64encode(json.dumps(profile,separators=(',',':')).encode()).decode()]
    lines.append('\t'.join(map(str,row)))
    if example:
        examples.append(dict(Algorithm=alg,Mode=mode,Padding=pad,Rounds=q,Delta=hex(delta),DataBigEndian=be,KeyBigEndian=kbe,IncludeLength=length,Drop=drop,KeyHex=key.hex(),IVHex=iv.hex(),PlainHex=plain.hex(),CipherHex=cipher.hex(),Profile=profile))

for alg in ['TEA','XTEA','XXTEA','RC4','AES']:
    for i in range(72 if alg == 'AES' else 48):
        c=config();mode='ECB';pad='PKCS7';q=32;delta=[0x9e3779b9,0,1,M][i%4];be=bool(i&1);kbe=bool(i&2);length=alg=='XXTEA' and i%2==1;drop=0
        plain=random_bytes([8,16,24,32][i%4]);key=random_bytes([16,24,32][i%3] if alg=='AES' else 16);iv=random_bytes(16 if alg=='AES' else 8)
        c['Plain'].update(XorHex='a55a' if i%3==0 else '',Add=(i*7)%200-100,Rotate=i%8,Reverse=bool(i&4),SwapBytes=[0,2,4,8][i%4])
        c['Cipher'].update(XorHex='123456' if i%4==0 else '',Add=i%23,Rotate=(i+3)%8,Reverse=bool(i&8),SwapBytes=4 if i%4==0 else 0)
        c['Key'].update(XorHex='63' if i%2==0 else '',Reverse=bool(i&4),SwapBytes=4 if i%5==0 else 0)
        if alg in ('TEA','XTEA','XXTEA'):
            t=c['Tea'];order=[0,1,2,3];RNG.shuffle(order)
            t.update(Left=[0,3,4,31][i%4],Right=[31,7,5,0][i%4],InitialSum=hex(RNG.randrange(2**32)),KeyOrder=','.join(map(str,order)),XorUpdate=bool(i&2),ReverseWords=bool(i&4),IndexShift=[0,11,31][i%3],ZRight=[0,5,6,31][i%4],YLeft=[2,3,31,0][i%4],YRight=[3,4,0,31][i%4],ZLeft=[4,5,31,0][i%4],EShift=[0,2,31][i%3])
            q=[0 if alg=='XXTEA' else 32,1,2,16,32,64][i%6]
            mode='ECB' if alg=='XXTEA' or i%3==0 else 'CBC'
            if length:pad='None'
        elif alg=='RC4':
            s=list(range(256));RNG.shuffle(s)
            c['Rc4'].update(SBoxHex=bytes(s).hex() if i%3==0 else '',ReverseS=bool(i&1),KsaRounds=1+i%3,KsaJ=i%256,KsaAdd=i*3%256,KeyOffset=i*7%256,KeyStride=[1,3,5,255][i%4],OutputOffset=i*13%256,InitialI=i*5%256,InitialJ=i*11%256,Step=[0,1,3,255][i%4],PrgaAdd=i*13%256,SwapBeforeOutput=bool(i&2),ExtraDrop=[0,1,768][i%3]);drop=i%17
        else:
            mode=['ECB','CBC','CTR','CFB8','CFB128','OFB'][i%6]
            if mode not in ('ECB','CBC'):pad='None'
            s=list(range(256));RNG.shuffle(s)
            c['Aes'].update(Rounds=[0,1,2,8,10,14,20,32][i%8],SBoxHex=bytes(s).hex() if i%3!=0 else '',CustomKeySBox=bool(i&2),RowShifts=','.join(str(RNG.randrange(4)) for _ in range(4)),NoMixColumns=i%5==0,FinalMix=bool(i&4),RconStart=[0,1,128,170][i%4],CounterOffset=12 if i%2 else 0,CounterBytes=4 if i%2 else 16,CounterLittleEndian=bool(i&1))
            if mode not in ('ECB','CBC') and i%7==0:
                plain=random_bytes(17);c['Plain']['SwapBytes']=0;c['Cipher']['SwapBytes']=0
        append((alg,mode,pad,q,delta,be,kbe,length,drop,key,iv,plain,c))
    # Documented, independently generated sample for each retained algorithm.
    c=config();mode='ECB';pad='PKCS7';length=alg=='XXTEA'
    if alg in ('TEA','XTEA','XXTEA'):c['Tea'].update(Left=3,Right=7,ZRight=6,YLeft=3,YRight=4,ZLeft=5)
    elif alg=='RC4':c['Rc4']['ReverseS']=True
    else:c['Aes']['SBoxHex']=bytes(n ^ 0x63 for n in SBOX).hex();mode='CBC'
    if alg=='XXTEA':pad='None'
    append((alg,mode,pad,0 if alg=='XXTEA' else 32,0x9e3779b9,False,False,length,0,b'Key' if alg=='RC4' else b'0123456789abcdef',bytes(16 if alg=='AES' else 8),'flag{中文_magic_wcydecode}'.encode(),c),True)

out=HERE/'testdata';out.mkdir(exist_ok=True)
(out/'magic.tsv').write_text('\n'.join(lines)+'\n',encoding='utf-8')
(out/'reference-examples.json').write_text(json.dumps(examples,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(f'Generated {len(lines)-1} independent modified-cipher cases and {len(examples)} documented samples')
