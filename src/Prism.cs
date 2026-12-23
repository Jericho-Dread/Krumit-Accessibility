using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace KrumitAccess
{
    // Prism 0.18.4 C ABI. Resolve from an absolute path outside BepInEx's managed plugin scan.
    internal sealed class Prism : IVoice
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Factory(IntPtr arg);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Release(IntPtr arg);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Output(IntPtr backend, byte[] utf8, byte interrupt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int StopFn(IntPtr backend);

        IntPtr module, context, backend;
        Release free, shutdown;
        Output output, speak;
        StopFn stop;
        public string Name { get; private set; }
        T Resolve<T>(string name) where T : Delegate
        {
            var ptr = GetProcAddress(module, "prism_" + name);
            if (ptr == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return (T)Marshal.GetDelegateForFunctionPointer(ptr, typeof(T));
        }

        public Prism(string path)
        {
            module = LoadLibraryExW(path, IntPtr.Zero, 0x1100); // DLL directory and System32
            if (module == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot load " + path);
            try
            {
                free = Resolve<Release>("backend_free");
                shutdown = Resolve<Release>("shutdown");
                output = Resolve<Output>("backend_output");
                speak = Resolve<Output>("backend_speak");
                stop = Resolve<StopFn>("backend_stop");
                context = Resolve<Factory>("init")(IntPtr.Zero);
                if (context == IntPtr.Zero) throw new InvalidOperationException("Prism initialization failed.");
                backend = Resolve<Factory>("registry_create_best")(context);
                if (backend == IntPtr.Zero) throw new InvalidOperationException("No Prism backend available.");
                Name = Marshal.PtrToStringAnsi(Resolve<Factory>("backend_name")(backend));
            }
            catch { Dispose(); throw; }
        }

        public void Say(string text, bool interrupt)
        {
            var bytes = Encoding.UTF8.GetBytes(text + "\0");
            byte replace = (byte)(interrupt ? 1 : 0);
            int status = output(backend, bytes, replace);
            if (status == 3) status = speak(backend, bytes, replace);
            if (status != 0) throw new InvalidOperationException("Prism output error " + status);
        }

        public void Stop() { if (backend != IntPtr.Zero) stop(backend); }
        public void Dispose()
        {
            if (backend != IntPtr.Zero) free(backend);
            if (context != IntPtr.Zero) shutdown(context);
            if (module != IntPtr.Zero) FreeLibrary(module);
            backend = context = module = IntPtr.Zero;
        }
    }
}
