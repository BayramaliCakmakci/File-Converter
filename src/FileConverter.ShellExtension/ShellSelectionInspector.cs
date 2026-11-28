using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace FileConverter.ShellExtension
{
    internal readonly struct SelectionSummary
    {
        public int TotalCount { get; }
        public int InspectedCount { get; }
        public bool AllImages { get; }
        public bool AllPdfs { get; }
        public bool AllConvertibleToPdf { get; }
        public bool AnySupported { get; }

        public SelectionSummary(
            int totalCount,
            int inspectedCount,
            bool allImages,
            bool allPdfs,
            bool allConvertibleToPdf,
            bool anySupported)
        {
            TotalCount = totalCount;
            InspectedCount = inspectedCount;
            AllImages = allImages;
            AllPdfs = allPdfs;
            AllConvertibleToPdf = allConvertibleToPdf;
            AnySupported = anySupported;
        }
    }

    internal static unsafe class ShellSelectionInspector
    {
        private const int SigdnFileSysPath = unchecked((int)0x80058000);

        public static SelectionSummary InspectFast(nint psiItemArray, int maxInspect = 64)
        {
            if (psiItemArray == nint.Zero)
            {
                return default;
            }

            uint totalCount = GetItemCount(psiItemArray);
            if (totalCount == 0)
            {
                return default;
            }

            uint limit = Math.Min(totalCount, (uint)maxInspect);
            int validPaths = 0;
            bool allImages = true;
            bool allPdfs = true;
            bool allConvertibleToPdf = true;
            bool anySupported = false;

            for (uint i = 0; i < limit; i++)
            {
                string? path = TryGetItemFileSystemPath(psiItemArray, i);
                if (string.IsNullOrWhiteSpace(path))
                {
                    allImages = false;
                    allPdfs = false;
                    allConvertibleToPdf = false;
                    continue;
                }

                validPaths++;
                string ext = Path.GetExtension(path);
                bool isImage = IsImageExtension(ext);
                bool isPdf = ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
                bool isDocToPdf = isImage || IsOfficeOrTextExtension(ext);

                if (!isImage) allImages = false;
                if (!isPdf) allPdfs = false;
                if (!isDocToPdf) allConvertibleToPdf = false;
                if (isImage || isPdf || isDocToPdf) anySupported = true;
            }

            if (validPaths == 0)
            {
                return default;
            }

            return new SelectionSummary(
                (int)totalCount,
                validPaths,
                allImages,
                allPdfs,
                allConvertibleToPdf,
                anySupported);
        }

        public static List<string> ReadAllSelectedPaths(nint psiItemArray)
        {
            var result = new List<string>();
            if (psiItemArray == nint.Zero)
            {
                return result;
            }

            uint count = GetItemCount(psiItemArray);
            for (uint i = 0; i < count; i++)
            {
                string? path = TryGetItemFileSystemPath(psiItemArray, i);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    result.Add(path);
                }
            }

            return result;
        }

        public static bool IsImageExtension(string ext)
        {
            return ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".webp", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".gif", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOfficeOrTextExtension(string ext)
        {
            return ext.Equals(".docx", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".pptx", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".txt", StringComparison.OrdinalIgnoreCase)
                   || ext.Equals(".md", StringComparison.OrdinalIgnoreCase);
        }

        private static uint GetItemCount(nint psiItemArray)
        {
            void** vtbl = *(void***)psiItemArray;
            // IShellItemArray::GetCount is slot 7
            var getCount = (delegate* unmanaged[Stdcall]<nint, uint*, int>)vtbl[7];
            uint count = 0;
            int hr = getCount(psiItemArray, &count);
            return hr >= 0 ? count : 0U;
        }

        private static string? TryGetItemFileSystemPath(nint psiItemArray, uint index)
        {
            void** arrayVtbl = *(void***)psiItemArray;
            // IShellItemArray::GetItemAt is slot 8
            var getItemAt = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)arrayVtbl[8];

            nint shellItem = nint.Zero;
            int hr = getItemAt(psiItemArray, index, &shellItem);
            if (hr < 0 || shellItem == nint.Zero)
            {
                return null;
            }

            try
            {
                void** itemVtbl = *(void***)shellItem;
                // IShellItem::GetDisplayName is slot 5
                var getDisplayName = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)itemVtbl[5];

                nint pszName = nint.Zero;
                int nameHr = getDisplayName(shellItem, SigdnFileSysPath, &pszName);
                if (nameHr < 0 || pszName == nint.Zero)
                {
                    return null;
                }

                try
                {
                    return Marshal.PtrToStringUni(pszName);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pszName);
                }
            }
            finally
            {
                void** itemVtbl = *(void***)shellItem;
                // IUnknown::Release is slot 2
                var release = (delegate* unmanaged[Stdcall]<nint, uint>)itemVtbl[2];
                release(shellItem);
            }
        }
    }
}
