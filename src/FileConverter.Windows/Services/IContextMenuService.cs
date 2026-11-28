using System.Threading.Tasks;

namespace FileConverter.Windows.Services
{
    public sealed class ContextMenuStatus
    {
        public bool IsWin11SparseRegistered { get; }
        public bool IsClassicRegistryRegistered { get; }
        public bool CanRegisterWin11Sparse { get; }

        public bool IsAnyRegistered => IsWin11SparseRegistered || IsClassicRegistryRegistered;

        public ContextMenuStatus(
            bool isWin11SparseRegistered,
            bool isClassicRegistryRegistered,
            bool canRegisterWin11Sparse)
        {
            IsWin11SparseRegistered = isWin11SparseRegistered;
            IsClassicRegistryRegistered = isClassicRegistryRegistered;
            CanRegisterWin11Sparse = canRegisterWin11Sparse;
        }
    }

    public interface IContextMenuService
    {
        ContextMenuStatus GetStatus();

        Task<string> RegisterAsync();

        Task<string> UnregisterAsync();
    }
}
