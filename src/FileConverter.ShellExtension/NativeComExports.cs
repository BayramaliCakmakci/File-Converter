using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace FileConverter.ShellExtension
{
    public static unsafe class NativeComExports
    {
        private const int S_OK = 0;
        private const int S_FALSE = 1;
        private const int E_NOINTERFACE = unchecked((int)0x80004002);
        private const int E_POINTER = unchecked((int)0x80004003);
        private const int E_NOTIMPL = unchecked((int)0x80004001);
        private const int E_FAIL = unchecked((int)0x80004005);
        private const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
        private const int CLASS_E_CLASSNOTAVAILABLE = unchecked((int)0x80040111);

        private const uint GetModuleHandleExFlagFromAddress = 0x00000004;
        private const uint GetModuleHandleExFlagUnchangedRefCount = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct ComInstance
        {
            public void** Vtbl;
            public int RefCount;
            public int KindOrCursor;
        }

        private static void** _classFactoryVtbl;
        private static void** _explorerCommandVtbl;
        private static void** _enumCommandVtbl;
        private static int _vtblInitialized;
        private static int _activeObjectCount;
        private static int _serverLockCount;
        private static string? _cachedModuleDirectory;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern int GetModuleHandleExW(uint dwFlags, nint lpModuleName, out nint phModule);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern uint GetModuleFileNameW(nint hModule, char* lpFilename, uint nSize);

        private static void EnsureVtablesInitialized()
        {
            if (Volatile.Read(ref _vtblInitialized) == 1)
            {
                return;
            }

            void** cf = (void**)NativeMemory.AllocZeroed(5, (nuint)sizeof(void*));
            cf[0] = (delegate* unmanaged[Stdcall]<ComInstance*, Guid*, void**, int>)&ClassFactory_QueryInterface;
            cf[1] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_AddRef;
            cf[2] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_Release;
            cf[3] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, Guid*, void**, int>)&ClassFactory_CreateInstance;
            cf[4] = (delegate* unmanaged[Stdcall]<ComInstance*, int, int>)&ClassFactory_LockServer;

            void** ec = (void**)NativeMemory.AllocZeroed(11, (nuint)sizeof(void*));
            ec[0] = (delegate* unmanaged[Stdcall]<ComInstance*, Guid*, void**, int>)&ExplorerCommand_QueryInterface;
            ec[1] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_AddRef;
            ec[2] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_Release;
            ec[3] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, nint*, int>)&ExplorerCommand_GetTitle;
            ec[4] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, nint*, int>)&ExplorerCommand_GetIcon;
            ec[5] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, nint*, int>)&ExplorerCommand_GetToolTip;
            ec[6] = (delegate* unmanaged[Stdcall]<ComInstance*, Guid*, int>)&ExplorerCommand_GetCanonicalName;
            ec[7] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, int, uint*, int>)&ExplorerCommand_GetState;
            ec[8] = (delegate* unmanaged[Stdcall]<ComInstance*, nint, nint, int>)&ExplorerCommand_Invoke;
            ec[9] = (delegate* unmanaged[Stdcall]<ComInstance*, uint*, int>)&ExplorerCommand_GetFlags;
            ec[10] = (delegate* unmanaged[Stdcall]<ComInstance*, void**, int>)&ExplorerCommand_EnumSubCommands;

            void** en = (void**)NativeMemory.AllocZeroed(7, (nuint)sizeof(void*));
            en[0] = (delegate* unmanaged[Stdcall]<ComInstance*, Guid*, void**, int>)&EnumCommand_QueryInterface;
            en[1] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_AddRef;
            en[2] = (delegate* unmanaged[Stdcall]<ComInstance*, uint>)&Common_Release;
            en[3] = (delegate* unmanaged[Stdcall]<ComInstance*, uint, void**, uint*, int>)&EnumCommand_Next;
            en[4] = (delegate* unmanaged[Stdcall]<ComInstance*, uint, int>)&EnumCommand_Skip;
            en[5] = (delegate* unmanaged[Stdcall]<ComInstance*, int>)&EnumCommand_Reset;
            en[6] = (delegate* unmanaged[Stdcall]<ComInstance*, void**, int>)&EnumCommand_Clone;

            if (Interlocked.CompareExchange(ref _vtblInitialized, 1, 0) == 0)
            {
                _classFactoryVtbl = cf;
                _explorerCommandVtbl = ec;
                _enumCommandVtbl = en;
            }
            else
            {
                NativeMemory.Free(cf);
                NativeMemory.Free(ec);
                NativeMemory.Free(en);
            }
        }

        private static ComInstance* AllocateInstance(void** vtbl, int kindOrCursor)
        {
            var inst = (ComInstance*)NativeMemory.AllocZeroed(1, (nuint)sizeof(ComInstance));
            inst->Vtbl = vtbl;
            inst->RefCount = 1;
            inst->KindOrCursor = kindOrCursor;
            Interlocked.Increment(ref _activeObjectCount);
            return inst;
        }

        private static string GetModuleDirectory()
        {
            if (_cachedModuleDirectory != null)
            {
                return _cachedModuleDirectory;
            }

            nint fnPtr = (nint)(delegate* unmanaged[Stdcall]<Guid*, Guid*, void**, int>)&DllGetClassObject;
            if (GetModuleHandleExW(GetModuleHandleExFlagFromAddress | GetModuleHandleExFlagUnchangedRefCount, fnPtr, out nint hModule) != 0
                && hModule != nint.Zero)
            {
                char* buffer = stackalloc char[1024];
                uint len = GetModuleFileNameW(hModule, buffer, 1024);
                if (len > 0 && len < 1024)
                {
                    string fullPath = new string(buffer, 0, (int)len);
                    string? dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        _cachedModuleDirectory = dir;
                        return dir;
                    }
                }
            }

            return AppContext.BaseDirectory;
        }

        [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject", CallConvs = new[] { typeof(CallConvStdcall) })]
        public static int DllGetClassObject(Guid* rclsid, Guid* riid, void** ppv)
        {
            if (ppv == null)
            {
                return E_POINTER;
            }

            *ppv = null;
            if (rclsid == null || riid == null)
            {
                return E_POINTER;
            }

            if (*rclsid != ShellGuids.RootCommandClsid)
            {
                return CLASS_E_CLASSNOTAVAILABLE;
            }

            EnsureVtablesInitialized();
            ComInstance* factory = AllocateInstance(_classFactoryVtbl, 0);
            int hr = ClassFactoryQueryInterfaceCore(factory, riid, ppv);
            ReleaseCore(factory);
            return hr;
        }

        [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow", CallConvs = new[] { typeof(CallConvStdcall) })]
        public static int DllCanUnloadNow()
        {
            return Volatile.Read(ref _activeObjectCount) == 0 && Volatile.Read(ref _serverLockCount) == 0
                ? S_OK
                : S_FALSE;
        }

        private static uint AddRefCore(ComInstance* self)
        {
            return (uint)Interlocked.Increment(ref self->RefCount);
        }

        private static uint ReleaseCore(ComInstance* self)
        {
            int remaining = Interlocked.Decrement(ref self->RefCount);
            if (remaining == 0)
            {
                NativeMemory.Free(self);
                Interlocked.Decrement(ref _activeObjectCount);
            }

            return (uint)Math.Max(0, remaining);
        }

        private static int ClassFactoryQueryInterfaceCore(ComInstance* self, Guid* riid, void** ppvObject)
        {
            if (ppvObject == null)
            {
                return E_POINTER;
            }

            if (riid != null && (*riid == ShellGuids.IUnknown || *riid == ShellGuids.IClassFactory))
            {
                *ppvObject = self;
                AddRefCore(self);
                return S_OK;
            }

            *ppvObject = null;
            return E_NOINTERFACE;
        }

        private static int ExplorerCommandQueryInterfaceCore(ComInstance* self, Guid* riid, void** ppvObject)
        {
            if (ppvObject == null)
            {
                return E_POINTER;
            }

            if (riid != null && (*riid == ShellGuids.IUnknown || *riid == ShellGuids.IExplorerCommand))
            {
                *ppvObject = self;
                AddRefCore(self);
                return S_OK;
            }

            *ppvObject = null;
            return E_NOINTERFACE;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static uint Common_AddRef(ComInstance* self) => AddRefCore(self);

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static uint Common_Release(ComInstance* self) => ReleaseCore(self);

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ClassFactory_QueryInterface(ComInstance* self, Guid* riid, void** ppvObject)
        {
            return ClassFactoryQueryInterfaceCore(self, riid, ppvObject);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ClassFactory_CreateInstance(ComInstance* self, nint pUnkOuter, Guid* riid, void** ppvObject)
        {
            if (ppvObject == null)
            {
                return E_POINTER;
            }

            *ppvObject = null;
            if (pUnkOuter != nint.Zero)
            {
                return CLASS_E_NOAGGREGATION;
            }

            if (riid == null)
            {
                return E_POINTER;
            }

            ComInstance* rootCmd = AllocateInstance(_explorerCommandVtbl, (int)CommandKind.Root);
            int hr = ExplorerCommandQueryInterfaceCore(rootCmd, riid, ppvObject);
            ReleaseCore(rootCmd);
            return hr;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ClassFactory_LockServer(ComInstance* self, int fLock)
        {
            if (fLock != 0)
            {
                Interlocked.Increment(ref _serverLockCount);
            }
            else
            {
                Interlocked.Decrement(ref _serverLockCount);
            }

            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_QueryInterface(ComInstance* self, Guid* riid, void** ppvObject)
        {
            return ExplorerCommandQueryInterfaceCore(self, riid, ppvObject);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetTitle(ComInstance* self, nint psiItemArray, nint* ppszName)
        {
            if (ppszName == null)
            {
                return E_POINTER;
            }

            string title = ShellMenuCommands.GetTitle((CommandKind)self->KindOrCursor);
            *ppszName = Marshal.StringToCoTaskMemUni(title);
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetIcon(ComInstance* self, nint psiItemArray, nint* ppszIcon)
        {
            if (ppszIcon == null)
            {
                return E_POINTER;
            }

            if ((CommandKind)self->KindOrCursor == CommandKind.Root)
            {
                string exePath = Path.Combine(GetModuleDirectory(), "FileConverter.Windows.exe");
                if (File.Exists(exePath))
                {
                    *ppszIcon = Marshal.StringToCoTaskMemUni($"{exePath},0");
                    return S_OK;
                }
            }

            *ppszIcon = nint.Zero;
            return E_NOTIMPL;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetToolTip(ComInstance* self, nint psiItemArray, nint* ppszInfotip)
        {
            if (ppszInfotip == null)
            {
                return E_POINTER;
            }

            *ppszInfotip = nint.Zero;
            return E_NOTIMPL;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetCanonicalName(ComInstance* self, Guid* pguidCommandName)
        {
            if (pguidCommandName == null)
            {
                return E_POINTER;
            }

            *pguidCommandName = ShellMenuCommands.GetCanonicalGuid((CommandKind)self->KindOrCursor);
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetState(ComInstance* self, nint psiItemArray, int fOkToBeSlow, uint* pCmdState)
        {
            if (pCmdState == null)
            {
                return E_POINTER;
            }

            try
            {
                SelectionSummary summary = ShellSelectionInspector.InspectFast(psiItemArray);
                *pCmdState = ShellMenuCommands.GetState((CommandKind)self->KindOrCursor, summary);
                return S_OK;
            }
            catch
            {
                *pCmdState = ShellMenuCommands.EcsHidden;
                return S_OK;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_Invoke(ComInstance* self, nint psiItemArray, nint pbc)
        {
            try
            {
                CommandKind kind = (CommandKind)self->KindOrCursor;
                if (kind == CommandKind.Root)
                {
                    kind = CommandKind.OpenInApp;
                }

                List<string> selectedPaths = ShellSelectionInspector.ReadAllSelectedPaths(psiItemArray);
                ShellMenuCommands.LaunchAction(kind, selectedPaths, GetModuleDirectory());
                return S_OK;
            }
            catch
            {
                return E_FAIL;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_GetFlags(ComInstance* self, uint* pFlags)
        {
            if (pFlags == null)
            {
                return E_POINTER;
            }

            *pFlags = ShellMenuCommands.GetFlags((CommandKind)self->KindOrCursor);
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int ExplorerCommand_EnumSubCommands(ComInstance* self, void** ppEnum)
        {
            if (ppEnum == null)
            {
                return E_POINTER;
            }

            if ((CommandKind)self->KindOrCursor != CommandKind.Root)
            {
                *ppEnum = null;
                return E_NOTIMPL;
            }

            *ppEnum = AllocateInstance(_enumCommandVtbl, kindOrCursor: 0);
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int EnumCommand_QueryInterface(ComInstance* self, Guid* riid, void** ppvObject)
        {
            if (ppvObject == null)
            {
                return E_POINTER;
            }

            if (riid != null && (*riid == ShellGuids.IUnknown || *riid == ShellGuids.IEnumExplorerCommand))
            {
                *ppvObject = self;
                AddRefCore(self);
                return S_OK;
            }

            *ppvObject = null;
            return E_NOINTERFACE;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int EnumCommand_Next(ComInstance* self, uint celt, void** pUICommand, uint* pceltFetched)
        {
            if (pUICommand == null)
            {
                return E_POINTER;
            }

            if (celt > 1 && pceltFetched == null)
            {
                return E_POINTER;
            }

            CommandKind[] items = ShellMenuCommands.SubCommands;
            uint fetched = 0;

            while (fetched < celt && self->KindOrCursor < items.Length)
            {
                CommandKind subKind = items[self->KindOrCursor++];
                pUICommand[fetched++] = AllocateInstance(_explorerCommandVtbl, (int)subKind);
            }

            if (pceltFetched != null)
            {
                *pceltFetched = fetched;
            }

            return fetched == celt ? S_OK : S_FALSE;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int EnumCommand_Skip(ComInstance* self, uint celt)
        {
            int next = self->KindOrCursor + (int)celt;
            int total = ShellMenuCommands.SubCommands.Length;
            if (next > total)
            {
                self->KindOrCursor = total;
                return S_FALSE;
            }

            self->KindOrCursor = next;
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int EnumCommand_Reset(ComInstance* self)
        {
            self->KindOrCursor = 0;
            return S_OK;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int EnumCommand_Clone(ComInstance* self, void** ppenum)
        {
            if (ppenum == null)
            {
                return E_POINTER;
            }

            *ppenum = AllocateInstance(_enumCommandVtbl, self->KindOrCursor);
            return S_OK;
        }
    }
}
