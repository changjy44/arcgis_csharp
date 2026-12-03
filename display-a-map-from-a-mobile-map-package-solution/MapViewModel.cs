//   Copyright 2021 Esri
//   Licensed under the Apache License, Version 2.0 (the "License");
//   you may not use this file except in compliance with the License.
//   You may obtain a copy of the License at
//
//   https://www.apache.org/licenses/LICENSE-2.0
//
//   Unless required by applicable law or agreed to in writing, software
//   distributed under the License is distributed on an "AS IS" BASIS,
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//   See the License for the specific language governing permissions and
//   limitations under the License.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using DevExpress.Mvvm;
using Esri.ArcGISRuntime.Data;
using Esri.ArcGISRuntime.Geometry;
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Mapping.Popups;

namespace DisplayAMapFromAMobileMapPackage
{
    public sealed record IdentifiedLayer(Layer Layer, IReadOnlyList<Popup> Features);

    public class MapViewModel : ViewModelBase
    {
        private const string MapFileName = "SMBuildings.mmpk";
        private const double ZoomStep = 2;
        private const double LineAndPointTolerancePixels = 5;
        private int _identifyRequest;

        public MapViewModel()
        {
            LoadMapCommand = new AsyncCommand(LoadMapAsync, () => Map is null);
            ZoomInCommand = new AsyncCommand(() => ZoomAsync(1 / ZoomStep), CanZoom);
            ZoomOutCommand = new AsyncCommand(() => ZoomAsync(ZoomStep), CanZoom);
            IdentifyLayersCommand = new AsyncCommand<Point>(IdentifyLayersAsync)
            {
                AllowMultipleExecution = true
            };
            CloseLayerDetailsCommand = new DelegateCommand(CloseLayerDetails);
        }

        public AsyncCommand LoadMapCommand { get; }
        public AsyncCommand ZoomInCommand { get; }
        public AsyncCommand ZoomOutCommand { get; }
        public AsyncCommand<Point> IdentifyLayersCommand { get; }
        public DelegateCommand CloseLayerDetailsCommand { get; }

        public IReadOnlyList<IdentifiedLayer> IdentifiedLayers
        {
            get => GetValue<IReadOnlyList<IdentifiedLayer>>() ?? Array.Empty<IdentifiedLayer>();
            private set => SetValue(value);
        }

        public bool IsLayerDetailsOpen
        {
            get => GetValue<bool>();
            private set => SetValue(value);
        }

        public Map? Map
        {
            get => GetValue<Map?>();
            private set => SetValue(value);
        }

        private async Task LoadMapAsync()
        {
            try
            {
                var package = new MobileMapPackage(Path.Combine(AppContext.BaseDirectory, MapFileName));
                await package.LoadAsync();
                Map = package.Maps.FirstOrDefault()
                    ?? throw new InvalidDataException("The package contains no maps.");

                ZoomInCommand.RaiseCanExecuteChanged();
                ZoomOutCommand.RaiseCanExecuteChanged();
            }
            catch (Exception error)
            {
                GetService<IMessageBoxService>()?.ShowMessage(
                    $"Could not open {MapFileName}. {error.Message}", "Map load failed");
            }
        }

        private async Task IdentifyLayersAsync(Point position)
        {
            if (Map is not { } map ||
                GetService<IMapNavigationService>()?.GetMapLocation(position) is not { } click)
            {
                return;
            }

            int request = ++_identifyRequest;
            IdentifiedLayers = Array.Empty<IdentifiedLayer>();

            try
            {
                double tolerance = click.UnitsPerPixel * LineAndPointTolerancePixels;
                var searchArea = new Envelope(
                    click.Location.X - tolerance, click.Location.Y - tolerance,
                    click.Location.X + tolerance, click.Location.Y + tolerance,
                    click.Location.SpatialReference);
                var matches = await Task.WhenAll(GetFeatureLayers(map.OperationalLayers).Select(
                    layer => QueryLayerAsync(layer, click.Location, searchArea)));
                if (request != _identifyRequest)
                {
                    return;
                }

                IdentifiedLayers = matches.OfType<IdentifiedLayer>().ToArray();
                IsLayerDetailsOpen = true;
            }
            catch (Exception error)
            {
                if (request == _identifyRequest)
                {
                    GetService<IMessageBoxService>()?.ShowMessage(error.Message, "Could not identify map layers");
                }
            }
        }

        private static IEnumerable<FeatureLayer> GetFeatureLayers(IEnumerable<Layer> layers)
        {
            foreach (var layer in layers.Reverse())
            {
                if (layer is FeatureLayer featureLayer)
                {
                    yield return featureLayer;
                }
                else if (layer is GroupLayer group)
                {
                    foreach (var child in GetFeatureLayers(group.Layers))
                    {
                        yield return child;
                    }
                }
            }
        }

        private static async Task<IdentifiedLayer?> QueryLayerAsync(
            FeatureLayer layer, MapPoint location, Envelope searchArea)
        {
            try
            {
                await layer.LoadAsync();
                if (layer.FeatureTable is not { HasGeometry: true, SpatialReference: { } spatialReference } table)
                {
                    return null;
                }

                Geometry geometry = table.GeometryType is GeometryType.Point or GeometryType.Multipoint or GeometryType.Polyline
                    ? searchArea
                    : location;
                var parameters = new QueryParameters
                {
                    Geometry = GeometryEngine.Project(geometry, spatialReference),
                    SpatialRelationship = SpatialRelationship.Intersects,
                    WhereClause = string.IsNullOrWhiteSpace(layer.DefinitionExpression) ? "1=1" : layer.DefinitionExpression,
                    ReturnGeometry = true
                };
                var result = await table.QueryFeaturesAsync(parameters);
                var features = result.Select(feature => new Popup(feature, layer.PopupDefinition)
                {
                    UserInput = location
                }).ToArray();

                return features.Length > 0 ? new IdentifiedLayer(layer, features) : null;
            }
            catch (Exception error)
            {
                Trace.TraceWarning("Could not query layer {0}: {1}", layer.Name, error);
                return null;
            }
        }

        private void CloseLayerDetails()
        {
            _identifyRequest++;
            IsLayerDetailsOpen = false;
            IdentifiedLayers = Array.Empty<IdentifiedLayer>();
        }

        private bool CanZoom() => Map is not null;

        private Task ZoomAsync(double scaleMultiplier) =>
            GetService<IMapNavigationService>()?.ZoomAsync(scaleMultiplier) ?? Task.CompletedTask;
    }
}
