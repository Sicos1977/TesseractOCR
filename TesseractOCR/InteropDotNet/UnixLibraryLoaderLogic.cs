//
// UnixLibraryLoaderLogic.cs
//
// Project URL: https://github.com/AndreyAkinshin/InteropDotNet
//
// Copyright (c) 2014 Andrey Akinshin
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NON INFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.
//

using System;
using System.Runtime.InteropServices;
using TesseractOCR.Helpers;

namespace TesseractOCR.InteropDotNet;

internal class UnixLibraryLoaderLogic : ILibraryLoaderLogic
{
    #region Consts
    private const int RtldNow = 2;
    #endregion

    #region Fields
    private static readonly string FileExtension = SystemManager.GetOperatingSystem() == OperatingSystem.MacOSX ? ".dylib" : ".so";
    private static readonly bool IsMusl = SystemManager.IsMusl();
    #endregion

    #region LoadLibrary
    public IntPtr LoadLibrary(string fileName)
    {
        var libraryHandle = IntPtr.Zero;

        try
        {
            Logger.LogInformation($"Trying to load native library '{fileName}'");

            UnixGetLastError();
            libraryHandle = UnixLoadLibrary(fileName, RtldNow);

            if (libraryHandle != IntPtr.Zero)
                Logger.LogInformation($"Successfully loaded native library '{fileName}' with handle '{libraryHandle}'");
            else
            {
                var detail = Marshal.PtrToStringAnsi(UnixGetLastError());
                if (string.IsNullOrEmpty(detail))
                    detail = "Check the library's native dependencies and dynamic linker search path.";
                var message = $"Failed to load native library '{fileName}': {detail}";
                Logger.LogError(message);
                if (IsLinux)
                    throw new DllNotFoundException(message);
            }
        }
        catch (DllNotFoundException) when (IsLinux)
        {
            throw;
        }
        catch (Exception exception)
        {
            var lastError = UnixGetLastError();
            Logger.LogError($"Failed to load native library '{fileName}', last error '{lastError}', inner Exception: {exception}");
        }

        return libraryHandle;
    }
    #endregion

    #region FreeLibrary
    public bool FreeLibrary(IntPtr libraryHandle)
    {
        return UnixFreeLibrary(libraryHandle) != 0;
    }
    #endregion

    #region GetProcAddress
    public IntPtr GetProcAddress(IntPtr libraryHandle, string functionName)
    {
        UnixGetLastError(); // Clearing previous errors

        try
        {
            Logger.LogDebug($"Trying to load native function '{functionName}' from the library with handle '{libraryHandle}'");
        
            var functionHandle = UnixGetProcAddress(libraryHandle, functionName);
            var errorPointer = UnixGetLastError();
        
            if (errorPointer != IntPtr.Zero)
                throw new Exception($"dlsym: {Marshal.PtrToStringAnsi(errorPointer)}");
        
            if (functionHandle != IntPtr.Zero && errorPointer == IntPtr.Zero)
                Logger.LogDebug($"Successfully loaded native function '{functionName}' with handle '{functionHandle}'");
            else
                Logger.LogError($"Failed to load native function '{functionName}', with handle '{functionHandle}', error pointer '{errorPointer}'");
        
            return functionHandle;

        }
        catch (Exception exception)
        {
            var lastError = UnixGetLastError();
            Logger.LogError($"Failed to load native function '{functionName}', last error '{lastError}', exception: {exception}");
            return IntPtr.Zero;
        }
    }
    #endregion

    #region FixUpLibraryName
    public string FixUpLibraryName(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return fileName;

        var operatingSystem = SystemManager.GetOperatingSystem();
        
        switch (operatingSystem)
        {
            case OperatingSystem.Unix when fileName == Interop.Constants.TesseractDllName:
                return "libtesseract.so.5";
            case OperatingSystem.Unix when fileName == Interop.Constants.LeptonicaDllName:
                return "libleptonica.so.6";
            case OperatingSystem.MacOSX when fileName == Interop.Constants.TesseractDllName:
                return "libtesseract.5.dylib";
            case OperatingSystem.MacOSX when fileName == Interop.Constants.LeptonicaDllName:
                return "libleptonica.6.dylib";
        }

        if (!fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
            fileName += FileExtension;

        if (!fileName.StartsWith("lib", StringComparison.OrdinalIgnoreCase))
            fileName = $"lib{fileName}";

        return fileName;
    }
    #endregion

    #region Native methods
    private static readonly bool IsLinux = SystemManager.GetOperatingSystem() == OperatingSystem.Unix;
    private static IntPtr UnixLoadLibrary(string fileName, int flags) => IsLinux ? (IsMusl ? MuslLinuxLoadLibrary(fileName, flags) : LinuxLoadLibrary(fileName, flags)) : MacLoadLibrary(fileName, flags);
    private static int UnixFreeLibrary(IntPtr handle) => IsLinux ? (IsMusl ? MuslLinuxFreeLibrary(handle) : LinuxFreeLibrary(handle)) : MacFreeLibrary(handle);
    private static IntPtr UnixGetProcAddress(IntPtr handle, string symbol) => IsLinux ? (IsMusl ? MuslLinuxGetProcAddress(handle, symbol) : LinuxGetProcAddress(handle, symbol)) : MacGetProcAddress(handle, symbol);
    private static IntPtr UnixGetLastError() => IsLinux ? (IsMusl ? MuslLinuxGetLastError() : LinuxGetLastError()) : MacGetLastError();

    private static IntPtr MuslLinuxLoadLibrary(string fileName, int flags) => SystemManager.GetPlatformName() switch
    {
        "x64" => MuslX64LoadLibrary(fileName, flags),
        "arm64" => MuslArm64LoadLibrary(fileName, flags),
        _ => throw new PlatformNotSupportedException($"Linux architecture '{SystemManager.GetPlatformName()}' is not supported.")
    };

    private static int MuslLinuxFreeLibrary(IntPtr handle) => SystemManager.GetPlatformName() switch
    {
        "x64" => MuslX64FreeLibrary(handle),
        "arm64" => MuslArm64FreeLibrary(handle),
        _ => throw new PlatformNotSupportedException($"Linux architecture '{SystemManager.GetPlatformName()}' is not supported.")
    };

    private static IntPtr MuslLinuxGetProcAddress(IntPtr handle, string symbol) => SystemManager.GetPlatformName() switch
    {
        "x64" => MuslX64GetProcAddress(handle, symbol),
        "arm64" => MuslArm64GetProcAddress(handle, symbol),
        _ => throw new PlatformNotSupportedException($"Linux architecture '{SystemManager.GetPlatformName()}' is not supported.")
    };

    private static IntPtr MuslLinuxGetLastError() => SystemManager.GetPlatformName() switch
    {
        "x64" => MuslX64GetLastError(),
        "arm64" => MuslArm64GetLastError(),
        _ => throw new PlatformNotSupportedException($"Linux architecture '{SystemManager.GetPlatformName()}' is not supported.")
    };

    [DllImport("libdl.so.2", EntryPoint = "dlopen")]
    private static extern IntPtr LinuxLoadLibrary(string fileName, int flags);
    [DllImport("libdl.so.2", EntryPoint = "dlclose")]
    private static extern int LinuxFreeLibrary(IntPtr handle);
    [DllImport("libdl.so.2", EntryPoint = "dlsym")]
    private static extern IntPtr LinuxGetProcAddress(IntPtr handle, string symbol);
    [DllImport("libdl.so.2", EntryPoint = "dlerror")]
    private static extern IntPtr LinuxGetLastError();

    [DllImport("/lib/ld-musl-x86_64.so.1", EntryPoint = "dlopen")]
    private static extern IntPtr MuslX64LoadLibrary(string fileName, int flags);
    [DllImport("/lib/ld-musl-x86_64.so.1", EntryPoint = "dlclose")]
    private static extern int MuslX64FreeLibrary(IntPtr handle);
    [DllImport("/lib/ld-musl-x86_64.so.1", EntryPoint = "dlsym")]
    private static extern IntPtr MuslX64GetProcAddress(IntPtr handle, string symbol);
    [DllImport("/lib/ld-musl-x86_64.so.1", EntryPoint = "dlerror")]
    private static extern IntPtr MuslX64GetLastError();

    [DllImport("/lib/ld-musl-aarch64.so.1", EntryPoint = "dlopen")]
    private static extern IntPtr MuslArm64LoadLibrary(string fileName, int flags);
    [DllImport("/lib/ld-musl-aarch64.so.1", EntryPoint = "dlclose")]
    private static extern int MuslArm64FreeLibrary(IntPtr handle);
    [DllImport("/lib/ld-musl-aarch64.so.1", EntryPoint = "dlsym")]
    private static extern IntPtr MuslArm64GetProcAddress(IntPtr handle, string symbol);
    [DllImport("/lib/ld-musl-aarch64.so.1", EntryPoint = "dlerror")]
    private static extern IntPtr MuslArm64GetLastError();

    [DllImport("libdl", EntryPoint = "dlopen")]
    private static extern IntPtr MacLoadLibrary(string fileName, int flags);
    [DllImport("libdl", EntryPoint = "dlclose")]
    private static extern int MacFreeLibrary(IntPtr handle);
    [DllImport("libdl", EntryPoint = "dlsym")]
    private static extern IntPtr MacGetProcAddress(IntPtr handle, string symbol);
    [DllImport("libdl", EntryPoint = "dlerror")]
    private static extern IntPtr MacGetLastError();
    #endregion
}