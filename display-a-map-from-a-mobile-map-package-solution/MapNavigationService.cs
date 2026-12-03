using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DevExpress.Mvvm.UI;
using Esri.ArcGISRuntime.Geometry;
using Esri.ArcGISRuntime.UI.Controls;

namespace DisplayAMapFromAMobileMapPackage
{
    public interface IMapNavigationService
    {
        Task ZoomAsync(double scaleMultiplier);
        (MapPoint Location, double UnitsPerPixel)? GetMapLocation(Point position);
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

        public (MapPoint Location, double UnitsPerPixel)? GetMapLocation(Point position)
        {
            if (AssociatedObject is MapView mapView &&
                double.IsFinite(mapView.UnitsPerPixel) && mapView.UnitsPerPixel > 0 &&
                mapView.ScreenToLocation(position) is { IsEmpty: false } location)
            {
                return (location, mapView.UnitsPerPixel);
            }

            return null;
        }
    }

    public class MapClickPositionConverter : EventArgsConverterBase<MouseButtonEventArgs>
    {
        protected override object Convert(object sender, MouseButtonEventArgs args) =>
            args.GetPosition((IInputElement)sender);
    }
}
