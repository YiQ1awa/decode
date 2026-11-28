"""Generate deterministic cross-language fixtures using independent native C.
Run on Linux with Python 3 + gcc. No external Python packages required.
"""
import ctypes as c
import pathlib
import random
import struct
import subprocess
import tempfile
import os

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / 'testdata'
OUT.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory() as temp:
    libpath = pathlib.Path(temp) / ('reference.dll' if os.name == 'nt' else 'reference.so')
    compiler = os.environ.get('WCYTEA_CC', r'D:\re\mingw64\bin\gcc.exe' if os.name == 'nt' else 'gcc')
    subprocess.run([compiler, '-shared', '-O2', '-Wall', '-Wextra', str(HERE / 'reference.c'), '-o', str(libpath)], check=True)
    lib = c.CDLL(str(libpath))
    rng = random.Random(0x574359544541)

    def data(n):
        return bytes(rng.randrange(256) for _ in range(n))

    def encrypt(alg, mode, padding, be, kbe, length, rounds, delta, key, iv, plain):
        order = '>' if be else '<'
        block = 4 if alg == 'XXTEA' else 8
        if length:
            buf = plain + bytes(-len(plain) % 4) + struct.pack(order + 'I', len(plain))
        elif padding == 'PKCS7':
            n = block - len(plain) % block
            buf = plain + bytes([n]) * n
        elif padding == 'Zero':
            buf = plain + bytes(-len(plain) % block)
        else:
            buf = plain
        k = (c.c_uint32 * 4)(*struct.unpack(('>' if kbe else '<') + '4I', key))
        if alg == 'XXTEA':
            n = len(buf) // 4
            v = (c.c_uint32 * n)(*struct.unpack(order + str(n) + 'I', buf))
            lib.xxtea_ref(v, k, c.c_uint(rounds), c.c_uint32(delta), c.c_uint(n))
            return struct.pack(order + str(n) + 'I', *v)
        result = bytearray()
        chain = iv
        for offset in range(0, len(buf), 8):
            b = buf[offset:offset + 8]
            if mode == 'CBC':
                b = bytes(x ^ y for x, y in zip(b, chain))
            v = (c.c_uint32 * 2)(*struct.unpack(order + '2I', b))
            getattr(lib, alg.lower() + '_ref')(v, k, c.c_uint(rounds), c.c_uint32(delta))
            chain = struct.pack(order + '2I', *v)
            result.extend(chain)
        return bytes(result)

    lines = ['# algorithm mode padding dataBE keyBE includeLength rounds delta keyHex ivHex plainHex cipherHex']
    for alg in ['TEA', 'XTEA', 'XXTEA']:
        for be in [False, True]:
            for kbe in [False, True]:
                for i in range(36):
                    mode = 'CBC' if alg != 'XXTEA' and i % 2 else 'ECB'
                    length = alg == 'XXTEA' and i % 2 == 1
                    padding = 'None' if length else ['None', 'PKCS7', 'Zero'][i % 3]
                    n = [1, 3, 4, 7, 8, 9, 16, 31, 32, 63, 128, 256][i % 12]
                    if not length and (padding == 'None' or (alg == 'XXTEA' and n < 5)):
                        n = max(8, (n + 7) // 8 * 8)
                    plain = data(n - 1) + bytes([rng.randrange(1, 256)])
                    rounds = [0 if alg == 'XXTEA' else 32, 1, 2, 16, 32, 64, 128, 255, 1024][i % 9]
                    delta = [0x9E3779B9, 0, 1, 0xFFFFFFFF, 0x80000000, 0x61C88647, 0x12345678][i % 7]
                    key, iv = data(16), data(8)
                    cipher = encrypt(alg, mode, padding, be, kbe, length, rounds, delta, key, iv, plain)
                    row = [alg, mode, padding, str(int(be)), str(int(kbe)), str(int(length)), str(rounds), hex(delta), key.hex(), iv.hex(), plain.hex(), cipher.hex()]
                    lines.append('\t'.join(row))
    (OUT / 'vectors.tsv').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    print(f'Generated {len(lines) - 1} independent C-reference cases')
    if os.name == 'nt':
        c.windll.kernel32.FreeLibrary(c.c_void_p(lib._handle))
