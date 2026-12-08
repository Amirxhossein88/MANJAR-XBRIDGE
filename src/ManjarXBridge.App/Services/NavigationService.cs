using System;
using System.Collections.Generic;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.ViewModels;
using ManjarXBridge.Core.Mvvm;

namespace ManjarXBridge.App.Services
{
    public interface INavigationService
    {
        ViewModelBase Current { get; }
        event Action<ViewModelBase> Navigated;
        void Navigate(PageKind kind);
        void Navigate(PageKind kind, bool forceReloadViewModel);
    }

    /// <summary>ViewModel-first navigation with per-page view model caching.</summary>
    public sealed class NavigationService : INavigationService
    {
        private readonly Func<PageKind, ViewModelBase> _factory;
        private readonly Dictionary<PageKind, ViewModelBase> _cache = new Dictionary<PageKind, ViewModelBase>();

        public event Action<ViewModelBase> Navigated;

        public ViewModelBase Current { get; private set; }

        public NavigationService(Func<PageKind, ViewModelBase> factory)
        {
            _factory = factory;
        }

        public void Navigate(PageKind kind) => Navigate(kind, false);

        public void Navigate(PageKind kind, bool forceReloadViewModel)
        {
            if (!forceReloadViewModel && _cache.TryGetValue(kind, out var cached))
            {
                Current = cached;
            }
            else
            {
                var vm = _factory(kind);
                _cache[kind] = vm;
                Current = vm;
            }

            Current?.OnNavigatedTo();
            Navigated?.Invoke(Current);
        }
    }
}
