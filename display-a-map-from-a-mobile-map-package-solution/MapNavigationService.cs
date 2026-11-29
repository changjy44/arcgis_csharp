using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DevExpress.Mvvm.UI;
using Esri.ArcGISRuntime.Data;
using Esri.ArcGISRuntime.UI.Controls;

namespace DisplayAMapFromAMobileMapPackage
{
    public interface IMapNavigationService
    {
        Task ZoomAsync(double scaleMultiplier);
        Task<IReadOnlyList<IdentifyLayerResult>> IdentifyLayersAsync(Point position);
    }

    public class MapNavigationService : ServiceBase, IMapNavigationService
    {
        public async Task ZoomAsync(double scaleMultiplier)
        {
            if (AssociatedObject is MapView mapView)
            {
                double targetScale = mapView.MapScale * scaleMultiplier;
                if (double.IsFinite(targetScale) && targetScale > 0)
                {
                    await mapView.SetViewpointScaleAsync(targetScale);
                }
            }
        }

        public Task<IReadOnlyList<IdentifyLayerResult>> IdentifyLayersAsync(Point position)
        {
            return AssociatedObject is MapView mapView && double.IsFinite(mapView.MapScale)
                ? mapView.IdentifyLayersAsync(position, tolerance: 0, returnPopupsOnly: false, maximumResultsPerLayer: -1)
                : Task.FromResult<IReadOnlyList<IdentifyLayerResult>>(Array.Empty<IdentifyLayerResult>());
        }
    }

    public class MapClickPositionConverter : EventArgsConverterBase<MouseButtonEventArgs>
    {
        protected override object Convert(object sender, MouseButtonEventArgs args) =>
            args.GetPosition((IInputElement)sender);
    }
}
