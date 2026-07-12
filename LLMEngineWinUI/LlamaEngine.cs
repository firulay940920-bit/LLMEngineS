using System;
using System.Runtime.InteropServices;

namespace LLMEngineWinUI
{
    public class LlamaEngine : IDisposable
    {
        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr Engine_Create();

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Engine_Destroy(IntPtr engine);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern bool Engine_LoadModel(IntPtr engine, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int threads, int ctx, bool use_gpu, bool context_in_ram);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Engine_UnloadModel(IntPtr engine);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Engine_Generate(IntPtr engine, [MarshalAs(UnmanagedType.LPUTF8Str)] string prompt);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Engine_Stop(IntPtr engine);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern bool Engine_IsGenerating(IntPtr engine);

        [DllImport("LLMDll.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr Engine_GetNewTokens(IntPtr engine);

        private IntPtr _enginePtr = IntPtr.Zero;

        public LlamaEngine()
        {
            _enginePtr = Engine_Create();
        }

        public bool LoadModel(string path, int threads = 4, int ctx = 2048, bool useGPU = true, bool contextInRAM = true)
        {
            return Engine_LoadModel(_enginePtr, path, threads, ctx, useGPU, contextInRAM);
        }

        public void UnloadModel()
        {
            Engine_UnloadModel(_enginePtr);
        }

        public void Generate(string prompt)
        {
            try
            {
                Engine_Generate(_enginePtr, prompt);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in Generate: {ex.Message}");
                App.LogCrash("LlamaEngine.Generate", ex);
            }
        }

        public void Stop()
        {
            Engine_Stop(_enginePtr);
        }

        public bool IsGenerating => Engine_IsGenerating(_enginePtr);

        public string GetNewTokens()
        {
            IntPtr ptr = Engine_GetNewTokens(_enginePtr);
            if (ptr == IntPtr.Zero) return string.Empty;
            return Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
        }

        public void Dispose()
        {
            if (_enginePtr != IntPtr.Zero)
            {
                Engine_Destroy(_enginePtr);
                _enginePtr = IntPtr.Zero;
            }
        }
    }
}
