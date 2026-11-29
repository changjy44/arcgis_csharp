using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DevExpress.Mvvm.UI;
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Mapping.Popups;
using Esri.ArcGISRuntime.UI.Controls;

namespace DisplayAMapFromAMobileMapPackage
{
    public interface IMapNavigationService
    {
        Task ZoomAsync(double scaleMultiplier);
        Task<Popup?> IdentifyPopupAsync(FeatureLayer layer, Point position);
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

        public async Task<Popup?> IdentifyPopupAsync(FeatureLayer layer, Point position)
        {
            if (AssociatedObject is not MapView mapView || !double.IsFinite(mapView.MapScale))
            {
                return null;
            }

            var result = await mapView.IdentifyLayerAsync(layer, position, tolerance: 0, returnPopupsOnly: true);
            if (result.Error is { } error)
            {
                throw error;
            }

            return result.Popups.FirstOrDefault();
        }
    }

    public class MapClickPositionConverter : EventArgsConverterBase<MouseButtonEventArgs>
    {
        protected override object Convert(object sender, MouseButtonEventArgs args) =>
            args.GetPosition((IInputElement)sender);
    }
}
