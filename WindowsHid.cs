using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.IO;
using System.Threading;
using System.ComponentModel;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace TriggerMint {
    internal static class Native {
        [StructLayout(LayoutKind.Sequential)] internal struct Interface {
            internal int cb; internal Guid cls; internal int flags; internal UIntPtr reserved;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Attributes {
            internal int size; internal ushort vendor,product,version;
        }
        [StructLayout(LayoutKind.Sequential,Size=64)] internal struct Caps {
            internal ushort usage,page,input,output,feature;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct Entry {
            internal uint size,uses,pid; internal UIntPtr heap;
            internal uint module,threads,parent; internal int priority; internal uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] internal string name;
        }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snapshot,ref Entry e);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32NextW(IntPtr snapshot,ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr SetupDiGetClassDevsW(ref Guid guid,IntPtr enumerator,IntPtr parent,uint flags);
        [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr devs,IntPtr info,ref Guid cls,uint index,ref Interface data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr devs,ref Interface data,IntPtr detail,int bytes,out int used,IntPtr other);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr devs);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sa,uint disposition,uint flags,IntPtr template);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h,ref Attributes attr);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr desc);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr desc);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr desc,out Caps caps);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool WriteFile(SafeFileHandle h,byte[] buf,int size,out int count,IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool CancelIoEx(SafeFileHandle h,IntPtr ov);

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);

        // Only names matching a profile leave the enumeration. No file paths or window titles.
        internal static string Running(Profile[] items,string previous) {
            IntPtr snapshot=CreateToolhelp32Snapshot(2,0);
            if(snapshot==new IntPtr(-1))return null;
            try {
                var match=new GamePicker(items,previous);
                uint foreground=0;
                GetWindowThreadProcessId(GetForegroundWindow(),out foreground);
                Entry e=new Entry(); e.size=(uint)Marshal.SizeOf(typeof(Entry));
                if(!Process32FirstW(snapshot,ref e))return null;
                do {match.See(e.name,e.pid==foreground);}
                while(Process32NextW(snapshot,ref e));
                return match.Result;
            } finally {CloseHandle(snapshot);}
        }

        internal static bool IsSony(string path) {
            if(path==null||!path.StartsWith(@"\\?\hid#",StringComparison.OrdinalIgnoreCase))return false;
            string id=path.Split('#')[1].ToLowerInvariant();
            return id.Contains("vid_054c&pid_0ce6") || id.Contains("vid_054c&pid_0df2") ||
                   id.Contains("vid&0002054c_pid&0ce6") || id.Contains("vid&0002054c_pid&0df2");
        }
        internal static List<string> Find() {
            List<string> result=new List<string>();
            Guid guid; HidD_GetHidGuid(out guid);
            IntPtr devs=SetupDiGetClassDevsW(ref guid,IntPtr.Zero,IntPtr.Zero,18);
            if(devs==new IntPtr(-1))throw new Win32Exception(Marshal.GetLastWin32Error());
            try {
                for(uint i=0;;i++) {
                    Interface it=new Interface(); it.cb=Marshal.SizeOf(typeof(Interface));
                    if(!SetupDiEnumDeviceInterfaces(devs,IntPtr.Zero,ref guid,i,ref it)) {
                        int error=Marshal.GetLastWin32Error();
                        if(error!=259)throw new Win32Exception(error);
                        break;
                    }
                    int len; SetupDiGetDeviceInterfaceDetailW(devs,ref it,IntPtr.Zero,0,out len,IntPtr.Zero);
                    if(len<8 || len>65536) continue;
                    IntPtr detail=Marshal.AllocHGlobal(len);
                    try {
                        Marshal.WriteInt32(detail,IntPtr.Size==8 ? 8:6);
                        if(SetupDiGetDeviceInterfaceDetailW(devs,ref it,detail,len,out len,IntPtr.Zero)) {
                            string path=Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                            if(IsSony(path))result.Add(path);
                        }
                    } finally {Marshal.FreeHGlobal(detail);}
                }
            } finally {SetupDiDestroyDeviceInfoList(devs);}
            return result;
        }
        internal static Caps Inspect(SafeFileHandle handle) {
            Attributes a=new Attributes(); a.size=Marshal.SizeOf(typeof(Attributes));
            if(!HidD_GetAttributes(handle,ref a) || a.vendor!=0x054c || (a.product!=0x0ce6 && a.product!=0x0df2))
                throw new IOException("Unsupported controller");
            IntPtr d;
            if(!HidD_GetPreparsedData(handle,out d))throw new IOException("HID descriptor unavailable");
            Caps caps;
            try {
                if(HidP_GetCaps(d,out caps)!=0x110000 || caps.page!=1 || caps.usage!=5)
                    throw new IOException("Unsupported HID collection");
            } finally {HidD_FreePreparsedData(d);}
            bool usb=caps.input==64 && (caps.output==48 || caps.output==63 || caps.output==64);
            bool bluetooth=caps.input==78 && (caps.output==78 || caps.output==547);
            if(!usb && !bluetooth)throw new IOException("Unknown HID report size "+caps.input+"/"+caps.output);
            return caps;
        }
    }

    internal sealed class Pad:IDisposable {
        internal readonly string Path;
        readonly SafeFileHandle output;
        readonly FileStream input;
        readonly int length;
        readonly byte[] data;
        readonly AsyncCallback readDone;
        internal readonly bool Bluetooth;
        internal volatile int Travel=-1;
        internal volatile bool Lost;
        volatile bool stopped;
        int seq;
        internal int Applied;
        internal int Writes;
        internal string Error="";
        internal int Attempted;
        internal Pad(string path) {
            if(!Native.IsSony(path))throw new ArgumentException();
            Path=path;
            output=Native.CreateFileW(path,0xc0000000U,3,IntPtr.Zero,3,0,IntPtr.Zero);
            if(output.IsInvalid) {
                int err=Marshal.GetLastWin32Error(); output.Dispose(); throw new Win32Exception(err);
            }
            try {
                Native.Caps caps=Native.Inspect(output);
                length=caps.output; Bluetooth=caps.input==78;
                data=new byte[caps.input];
                SafeFileHandle rd=Native.CreateFileW(path,0x80000000U,3,IntPtr.Zero,3,0x40000000U,IntPtr.Zero);
                if(!rd.IsInvalid) {
                    try {
                        input=new FileStream(rd,FileAccess.Read,1,true);
                        readDone=OnData;
                        Begin();
                    } catch(IOException) {rd.Dispose();}
                    catch(UnauthorizedAccessException) {rd.Dispose();}
                } else rd.Dispose();
            } catch { output.Dispose();throw; }
        }
        void Begin() {
            if(stopped)return;
            try { input.BeginRead(data,0,data.Length,readDone,null); }
            catch(ObjectDisposedException) {Lost=true;}
            catch(IOException) {Lost=true;}
            catch(UnauthorizedAccessException) {Lost=true;}
        }
        void OnData(IAsyncResult a) {
            try {
                int n=input.EndRead(a);
                if(stopped)return;
                if(n==0){Lost=true;return;}
                int v=Wire.Travel(data,n,Bluetooth);
                if(v>=0)Travel=v;
                if(a.CompletedSynchronously) ThreadPool.QueueUserWorkItem(delegate {Begin();});
                else Begin();
            } catch(ObjectDisposedException) {Lost=true;}
              catch(IOException) {Lost=true;}
            catch(UnauthorizedAccessException) {Lost=true;}
              catch(OperationCanceledException) {Lost=true;}
        }
        internal bool Send(Feel f) {
            if(stopped)return false;
            int sent;
            byte[] buf=Wire.Packet(f,Bluetooth,length,seq++);
            Attempted=f.Id;
            if(!Native.WriteFile(output,buf,buf.Length,out sent,IntPtr.Zero) || sent!=buf.Length) {
                int err=Marshal.GetLastWin32Error();
                Error="HID write failed "+err;
                if(err==1167 || err==6)Lost=true;
                return false;
            }
            Applied=f.Id; Writes++; Error=""; return true;
        }
        public void Dispose() {
            if(stopped)return;
            if(Applied!=0 || Error!="")Send(Feel.Off);
            stopped=true;
            if(input!=null) {
                try {Native.CancelIoEx(input.SafeFileHandle,IntPtr.Zero);}
                catch(ObjectDisposedException) {}
                input.Dispose();
            }
            output.Dispose();
        }
    }
}
