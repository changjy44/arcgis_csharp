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
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Mapping.Popups;

namespace DisplayAMapFromAMobileMapPackage
{
    public sealed record IdentifiedLayer(Layer Layer, IReadOnlyList<Popup> Features);

    public class MapViewModel : ViewModelBase
    {
        private const string MapFileName = "SMBuildings.mmpk";
        private const double ZoomStep = 2;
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
            if (Map is not { } map || GetService<IMapNavigationService>() is not { } mapViewService)
            {
                return;
            }

            int request = ++_identifyRequest;
            IdentifiedLayers = Array.Empty<IdentifiedLayer>();

            try
            {
                var results = await mapViewService.IdentifyLayersAsync(position);
                if (request != _identifyRequest)
                {
                    return;
                }

                var identifiedLayers = new List<IdentifiedLayer>();
                foreach (var result in results)
                {
                    if (result.LayerContent is Layer layer && layer.IsVisible && map.OperationalLayers.Contains(layer))
                    {
                        var features = GetFeatureDetails(result).ToArray();
                        if (features.Length > 0)
                        {
                            identifiedLayers.Add(new IdentifiedLayer(layer, features));
                        }
                    }
                }

                IdentifiedLayers = identifiedLayers;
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

        private static IEnumerable<Popup> GetFeatureDetails(IdentifyLayerResult result)
        {
            if (result.Error is { } error)
            {
                Trace.TraceWarning("Could not identify layer {0}: {1}", result.LayerContent.Name, error);
            }

            var features = result.Popups.Count > 0
                ? result.Popups
                : result.GeoElements.Select(Popup.FromGeoElement);
            return features.Concat(result.SublayerResults.SelectMany(GetFeatureDetails));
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
