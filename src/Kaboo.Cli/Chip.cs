using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

sealed class Chip : SafeHandleZeroOrMinusOneIsInvalid
{
    const string Dll = "Kaboo.Chips";
    [DllImport(Dll)] internal static extern int abi();
    [DllImport(Dll)] static extern IntPtr create_chip(int type);
    [DllImport(Dll)] static extern void release_chip(IntPtr chip);
    [DllImport(Dll)] static extern int write_chip(Chip chip,int address,int value);
    [DllImport(Dll)] static extern int load_sample(Chip chip,byte[] data,int count);
    [DllImport(Dll)] static extern int render_chip(Chip chip,[Out] float[] output,int frames);

    public Chip(int type) : base(true)
    {
        if (abi()!=1) throw new IOException("音源ABI不一致");
        SetHandle(create_chip(type));
        if(IsInvalid) throw new IOException("音源の初期化失敗");
    }
    protected override bool ReleaseHandle(){release_chip(handle); return true;}
    public void Write(int address,int value) => Check(write_chip(this,address,value));
    public void Load(byte[] bytes) => Check(load_sample(this,bytes,bytes.Length));
    public void Render(float[] output,int frames)
    {
        if (frames<1 || frames>1024 || output.Length<frames*2) throw new ArgumentOutOfRangeException(nameof(frames));
        Check(render_chip(this,output,frames));
    }
    static void Check(int status)
    {
        if(status!=0) throw new IOException("音源処理失敗");
    }
}
