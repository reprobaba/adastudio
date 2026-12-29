using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace AdaStudio {
    internal static class Microphone {
        [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {
            public ushort Tag,Channels;public uint Rate,BytesPerSecond;public ushort BlockAlign,Bits,Extra;
        }
        [StructLayout(LayoutKind.Sequential)] struct Header {
            public IntPtr Data;public uint Length,Recorded;public UIntPtr User;public uint Flags,Loops;public IntPtr Next,Reserved;
        }
        [DllImport("winmm")] static extern uint waveInOpen(out IntPtr h,uint device,ref Format f,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm")] static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,uint size);
        [DllImport("winmm")] static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,uint size);
        [DllImport("winmm")] static extern uint waveInAddBuffer(IntPtr h,IntPtr p,uint size);
        [DllImport("winmm")] static extern uint waveInStart(IntPtr h);
        [DllImport("winmm")] static extern uint waveInReset(IntPtr h);
        [DllImport("winmm")] static extern uint waveInClose(IntPtr h);
        const int Chunk=3200; // 100 ms, signed 16-bit mono, 16 kHz
        static void Check(uint code){
            if(code!=0)throw new InvalidOperationException("Mikrofon açılamadı veya bağlantısı kesildi ("+code+"). Windows ses girişini ve mikrofon iznini kontrol et.");
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Caps{
            public ushort Mid,Pid;public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;
            public uint Formats;public ushort Channels,Reserved;
        }
        [DllImport("winmm")] static extern uint waveInGetNumDevs();
        [DllImport("winmm",CharSet=CharSet.Unicode)] static extern uint waveInGetDevCapsW(UIntPtr index,out Caps caps,uint size);
        public static string[][] List(){
            var devices=new List<string[]>();
            for(uint i=0;i<waveInGetNumDevs();i++){
                if(waveInGetDevCapsW((UIntPtr)i,out Caps caps,(uint)Marshal.SizeOf(typeof(Caps)))==0)
                    devices.Add(new[]{i+"|"+caps.Name,caps.Name});
            }
            return devices.ToArray();
        }
        public static void Run(Action<byte[]> deliver,CancellationToken stop,string device="",int sensitivity=50){
            uint index=UInt32.MaxValue;
            if(device!=""){
                if(!Array.Exists(List(),d=>d[0]==device))throw new InvalidOperationException("Seçili mikrofon bulunamadı. Ayarlar’dan yeni bir giriş seç.");
                index=uint.Parse(device.Split('|')[0]);
            }
            double gain=Math.Pow(2,(sensitivity-50)/32d);
            stop.ThrowIfCancellationRequested();
            using(var ready=new AutoResetEvent(false)){
                var format=new Format{Tag=1,Channels=1,Rate=16000,BytesPerSecond=32000,BlockAlign=2,Bits=16};
                IntPtr h;Check(waveInOpen(out h,index,ref format,ready.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000));
                uint size=(uint)Marshal.SizeOf(typeof(Header));
                var addresses=new List<IntPtr>();var buffers=new List<IntPtr>();int prepared=0;
                try{
                    for(int i=0;i<12;i++){
                        var data=Marshal.AllocHGlobal(Chunk);buffers.Add(data);
                        var addr=Marshal.AllocHGlobal((int)size);addresses.Add(addr);
                        Marshal.StructureToPtr(new Header{Data=data,Length=Chunk},addr,false);
                        Check(waveInPrepareHeader(h,addr,size));prepared++;
                        Check(waveInAddBuffer(h,addr,size));
                    }
                    Check(waveInStart(h));int next=0;
                    var waits=new WaitHandle[]{stop.WaitHandle,ready};
                    while(!stop.IsCancellationRequested){
                        int result=WaitHandle.WaitAny(waits,5000);
                        if(result==0)break;
                        if(result==WaitHandle.WaitTimeout)throw new InvalidOperationException("Mikrofondan ses verisi gelmiyor. Windows’ta giriş aygıtını seç.");
                        while(!stop.IsCancellationRequested){
                            var address=addresses[next];var header=(Header)Marshal.PtrToStructure(address,typeof(Header));
                            if((header.Flags&1)==0)break;
                            if(header.Recorded>0){
                                var data=new byte[Math.Min(header.Recorded,Chunk)];
                                Marshal.Copy(header.Data,data,0,data.Length);
                                if(sensitivity!=50)for(int i=0;i+1<data.Length;i+=2){
                                    int sample=(int)Math.Max(short.MinValue,Math.Min(short.MaxValue,BitConverter.ToInt16(data,i)*gain));
                                    data[i]=(byte)sample;data[i+1]=(byte)(sample>>8);
                                }
                                deliver(data);
                            }
                            Check(waveInAddBuffer(h,address,size));next=(next+1)%addresses.Count;
                        }
                    }
                }finally{
                    waveInReset(h);
                    for(int i=0;i<prepared;i++)waveInUnprepareHeader(h,addresses[i],size);
                    waveInClose(h);
                    foreach(var address in addresses)Marshal.FreeHGlobal(address);
                    foreach(var data in buffers)Marshal.FreeHGlobal(data);
                }
            }
        }
    }
}
