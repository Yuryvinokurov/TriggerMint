using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;

namespace TriggerMint {
    internal static class Checks {
        static void Assert(bool condition,string details) {
            if(!condition)throw new Exception(details);
        }
        internal static void SelfTest() {
            Assert(!Native.IsSony(@"\\?\HID#Vid_045E&Pid_0CE6#foo"),"Non-Sony controller");
            Assert(Native.IsSony(@"\\?\HID#VID_054C&PID_0CE6&MI_03#foo"),"USB name");
            Assert(Native.IsSony(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054C_PID&0CE6#foo"),"BT name");
            byte[] usb=Wire.Packet(Feel.West,false,48,0);
            Assert(usb[0]==2 && usb[1]==12 && usb[11]==0x25 && usb[12]==144 && usb[14]==4 && usb[22]==33 && usb[23]==28 && usb[24]==0 && BitConverter.ToUInt32(usb,25)==0x1240,"USB reference");
            byte[] bt=Wire.Packet(Feel.West,true,78,0);
            Assert(bt[0]==49 && bt[2]==16 && bt[3]==12 && BitConverter.ToUInt32(bt,74)==0x1b7952b6u,"BT reference CRC");
            Assert(Wire.Packet(Feel.Off,true,547,17)[1]==16,"BT sequence");
            byte[] input=new byte[64]; input[0]=1; input[5]=241; input[6]=37;
            Assert(Wire.Travel(input,64,false)==(241+37*256),"USB input");
            byte[] ext=new byte[78]; ext[0]=0x31; ext[6]=12; ext[7]=144;
            BitConverter.GetBytes(Wire.Check(0xa1,ext,74)).CopyTo(ext,74);
            Assert(Wire.Travel(ext,78,true)==(12+144*256),"BT extended input");
            ext[7]^=1;Assert(Wire.Travel(ext,78,true)==-1,"BT invalid CRC");
            ext[0]=1;ext[8]=15;ext[9]=150;Assert(Wire.Travel(ext,78,true)==(15+150*256),"BT basic");
            Assert(Wire.Travel(ext,2,true)==-1 && Wire.Travel(null,64,false)==-1,"Short input");
            bool rejected=false;
            try {Wire.Packet(Feel.Hit,true,64,0);}catch(ArgumentOutOfRangeException){rejected=true;}
            Assert(rejected,"Bad size");
            int count=0;
            foreach(int n in new int[]{48,63,64,78,547}) {
                bool radio=n>=78;
                int baseIndex=radio?3:1;
                for(int l=0;l<=6;l++)for(int r=0;r<=7;r++)for(int s=2;s<=6;s++) {
                    byte[] packet=Wire.Packet(new Feel(l,r,s),radio,n,count++);
                    int a=baseIndex+10, b=baseIndex+21;
                    Assert(packet[baseIndex]==12 && packet[a]==(r==0?5:37) && packet[b]==(l==0?5:33),"Trigger modes");
                    for(int i=baseIndex+1;i<n;i++) {
                        if((i>=a&&i<b+11)||(radio && i>=74 && i<78))continue;
                        Assert(packet[i]==0,"Unexpected output field");
                    }
                    if(l==0 && r==0) for(int i=a;i<b+11;i++)if(i!=a&&i!=b)Assert(packet[i]==0,"Off");
                }
            }
            Assert(new Feel(-1,15,100).Id==76,"Intensity bounds");
            Console.WriteLine("PASS: "+ count +" packet variants; USB/BT; reference CRC; reset and untouched fields.");
        }
    }
}
