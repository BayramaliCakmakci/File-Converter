using System;

namespace FileConverter.ShellExtension
{
    public static class ShellGuids
    {
        public static readonly Guid IUnknown = new Guid("00000000-0000-0000-C000-000000000046");
        public static readonly Guid IClassFactory = new Guid("00000001-0000-0000-C000-000000000046");
        public static readonly Guid IExplorerCommand = new Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");
        public static readonly Guid IEnumExplorerCommand = new Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8");
        public static readonly Guid IShellItemArray = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b");
        public static readonly Guid IShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");

        public static readonly Guid RootCommandClsid = new Guid("8F4E7C92-3B6A-4D51-9E2C-7A1B5F8D4C30");
    }
}
