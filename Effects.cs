using System;

// No config parsing from any third-party tool. Only the two trigger flags
// are enabled in these HID output reports. No rumble, mic, LED or audio flags.
namespace TriggerMint {
    internal struct Feel {
        internal readonly int L, R, Start;
        internal Feel(int l, int r, int start) {
            L=Math.Min(6,Math.Max(0,l)); R=Math.Min(7,Math.Max(0,r));
            Start=Math.Min(6,Math.Max(2,start));
        }
        internal bool Free { get {return L==0 && R==0;} }
        internal int Id {get {return Free?0:(L*100+R*10+(R==0?0:Start));}}
        internal static readonly Feel Off = new Feel(0,0,3);
        internal static readonly Feel West = new Feel(2,5,4);
        internal static readonly Feel Hit = new Feel(1,4,3);
    }

    internal static class Wire {
        static void Put32(byte[] p,int offset,uint v) {
            for (int i=0;i<4;i++) p[offset+i]=(byte)(v>>(i*8));
        }
        static uint Step(uint crc, byte octet) {
            crc^=octet;
            for(int j=0;j<8;j++) crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0u);
            return crc;
        }
        internal static uint Check(byte prefix,byte[] p,int n) {
            uint state=Step(0xffffffffu,prefix);
            for (int i=0;i<n;i++) state=Step(state,p[i]);
            return ~state;
        }
        internal static byte[] Packet(Feel feel,bool bt,int length,int sequence) {
            if (bt ? (length!=78 && length!=547) : (length!=48 && length!=63 && length!=64))
                throw new ArgumentOutOfRangeException("length");
            byte[] p=new byte[length];
            int b=bt?3:1;
            if (bt) {p[0]=0x31; p[1]=(byte)((sequence&15)<<4); p[2]=0x10;}
            else p[0]=0x02;
            p[b]=0x0c;
            int right=b+10, left=b+21;
            p[right]=p[left]=0x05;
            if(feel.L!=0) {
                // Short ramp of resistance, then free travel for a long hold.
                int mask=0; uint levels=0;
                for(int zone=2;zone<=4;zone++) {
                    mask |= 1<<zone;
                    levels |= (uint)(feel.L-1)<<(3*zone);
                }
                p[left]=0x21; p[left+1]=(byte)mask; p[left+2]=(byte)(mask>>8);
                Put32(p,left+3,levels);
            }
            if(feel.R!=0) {
                // Detent, then release before the end of the travel.
                int end=Math.Min(8,feel.Start+((feel.R<=4)?2:3));
                int mask=(1<<feel.Start)|(1<<end);
                p[right]=0x25; p[right+1]=(byte)mask; p[right+2]=(byte)(mask>>8);
                p[right+3]=(byte)(feel.R-1);
            }
            if(bt) Put32(p,74,Check(0xa2,p,74));
            return p;
        }

        // L2 and R2 only, with no keyboard, stick or button logging.
        internal static int Travel(byte[] p,int n,bool bt) {
            if(p==null || n<10 || n>p.Length) return -1;
            if(!bt && n==64 && p[0]==1) return p[5]|(p[6]<<8);
            if(bt && p[0]==0x31 && n>=78 && BitConverter.ToUInt32(p,74)==Check(0xa1,p,74))
                return p[6]|(p[7]<<8);
            if(bt && p[0]==1) return p[8]|(p[9]<<8);
            return -1;
        }
    }
}
