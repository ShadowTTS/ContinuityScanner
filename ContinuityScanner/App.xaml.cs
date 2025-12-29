using System;
using System.Linq;
using System.Windows;
using Microsoft.Build.Locator;

namespace ContinuityScanner
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            if (!MSBuildLocator.IsRegistered)
            {
                // Query only for .NET SDKs to avoid legacy VS 2017/2019 conflicts
                var instances = MSBuildLocator.QueryVisualStudioInstances()
                                              .Where(i => i.DiscoveryType == DiscoveryType.DotNetSdk)
                                              .ToList();

                if (instances.Any())
                {
                    MSBuildLocator.RegisterInstance(instances.OrderByDescending(x => x.Version).First());
                }
                else
                {
                    // Absolute last resort for .NET 9.0
                    MSBuildLocator.RegisterDefaults();
                }
            }
            base.OnStartup(e);
        }
    }
}