/* Independent uint32 reference for validation only, not linked into the EXE.
   TEA / XTEA formulae: Wheeler & Needham's public reference routines:
   https://www.cl.cam.ac.uk/ftp/papers/djw-rmn/djw-rmn-tea.html
   https://www.cix.co.uk/~klockstone/xtea.pdf
   Corrected Block TEA: https://www.cl.cam.ac.uk/ftp/users/djw3/xxtea.ps
   Explicit counted loops permit custom delta=0 and even deltas. */
#include <stdint.h>
void tea_ref(uint32_t *v, const uint32_t *k, unsigned q, uint32_t d) {
    uint32_t a=v[0],b=v[1],s=0;
    while(q--) { s+=d; a+=((b<<4)+k[0])^(b+s)^((b>>5)+k[1]); b+=((a<<4)+k[2])^(a+s)^((a>>5)+k[3]); }
    v[0]=a;v[1]=b;
}
void xtea_ref(uint32_t *v, const uint32_t *k, unsigned q, uint32_t d) {
    uint32_t a=v[0],b=v[1],s=0;
    while(q--) { a+=(((b<<4)^(b>>5))+b)^(s+k[s&3]);s+=d;b+=(((a<<4)^(a>>5))+a)^(s+k[(s>>11)&3]); }
    v[0]=a;v[1]=b;
}
#define MX ((((z>>5)^(y<<2))+((y>>3)^(z<<4)))^((sum^y)+(k[(p&3)^e]^z)))
void xxtea_ref(uint32_t *v, const uint32_t *k, unsigned q, uint32_t d, unsigned n) {
    uint32_t z=v[n-1],y,sum=0,e; unsigned p;
    if(!q) q=6+52/n;
    while(q--) {sum+=d;e=(sum>>2)&3;for(p=0;p<n-1;p++){y=v[p+1];z=v[p]+=MX;}y=v[0];z=v[n-1]+=MX;}
}
