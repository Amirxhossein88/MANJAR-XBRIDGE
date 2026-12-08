using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.Compatibility.Stubs;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Compatibility
{
    /// <summary>
    /// Central registry of compatibility/rendering providers. Future versions register
    /// real engines here; the UI always renders the live status it is given.
    /// </summary>
    public sealed class CompatibilityRegistry
    {
        private readonly ILogger _logger;
        private readonly List<ICompatibilityProvider> _providers;

        public CompatibilityRegistry(ILogger logger, IEngineLocator engineLocator)
        {
            _logger = logger;
            _providers = DefaultProviders.CreateAll(logger, engineLocator);
        }

        public IReadOnlyList<ICompatibilityProvider> Providers => _providers;

        public List<ProviderDescriptor> BuildDescriptors()
        {
            var list = new List<ProviderDescriptor>();
            foreach (var provider in _providers)
            {
                try
                {
                    list.Add(new ProviderDescriptor
                    {
                        Id = provider.Id,
                        DisplayName = provider.DisplayName,
                        Category = provider.Category,
                        Description = provider.Description,
                        Status = provider.Status,
                        StatusDetail = provider.StatusDetail,
                        PlannedTarget = provider.PlannedTarget
                    });
                }
                catch (Exception ex)
                {
                    _logger?.Warn("compat", "Failed to describe provider " + provider.Id, ex);
                }
            }
            return list;
        }

        public int CountByStatus(ProviderStatus status) => _providers.Count(p => p.Status == status);
    }
}
