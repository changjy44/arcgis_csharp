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
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using DevExpress.Mvvm;
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Mapping.Popups;

namespace DisplayAMapFromAMobileMapPackage
{
    public class MapViewModel : ViewModelBase
    {
        private const string MapFileName = "SMBuildings.mmpk";
        private const double ZoomStep = 2;
        private static readonly string[] BuildingLayerNames =
        {
            "LARIAC6_BUILDINGS_2020",
            "LARIAC5_BUILDINGS_DELETED_2020"
        };

        private int _identifyRequest;
        private FeatureLayer? _buildingPopupLayer;

        public MapViewModel()
        {
            LoadMapCommand = new AsyncCommand(LoadMapAsync, () => Map is null);
            ZoomInCommand = new AsyncCommand(() => ZoomAsync(1 / ZoomStep), CanZoom);
            ZoomOutCommand = new AsyncCommand(() => ZoomAsync(ZoomStep), CanZoom);
            IdentifyBuildingCommand = new AsyncCommand<Point>(IdentifyBuildingAsync)
            {
                AllowMultipleExecution = true
            };
            CloseBuildingPopupCommand = new DelegateCommand(CloseBuildingPopup);
        }

        public AsyncCommand LoadMapCommand { get; }
        public AsyncCommand ZoomInCommand { get; }
        public AsyncCommand ZoomOutCommand { get; }
        public AsyncCommand<Point> IdentifyBuildingCommand { get; }
        public DelegateCommand CloseBuildingPopupCommand { get; }

        public Popup? BuildingPopup
        {
            get => GetValue<Popup?>();
            private set => SetValue(value);
        }

        public Point BuildingPopupPosition
        {
            get => GetValue<Point>();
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

        private async Task IdentifyBuildingAsync(Point position)
        {
            if (Map is not { } map || GetService<IMapNavigationService>() is not { } mapViewService)
            {
                return;
            }

            CloseBuildingPopup();
            int request = _identifyRequest;

            try
            {
                foreach (string layerName in BuildingLayerNames)
                {
                    var layer = map.OperationalLayers.OfType<FeatureLayer>()
                        .FirstOrDefault(layer => layer.Name == layerName && layer.IsVisible);
                    if (layer is null)
                    {
                        continue;
                    }

                    var popup = await mapViewService.IdentifyPopupAsync(layer, position);
                    if (request != _identifyRequest)
                    {
                        return;
                    }

                    if (popup is not null && layer.IsVisible)
                    {
                        _buildingPopupLayer = layer;
                        layer.PropertyChanged += OnBuildingPopupLayerPropertyChanged;
                        BuildingPopupPosition = position;
                        BuildingPopup = popup;
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                if (request == _identifyRequest)
                {
                    GetService<IMessageBoxService>()?.ShowMessage(
                        error.Message, "Could not read building information");
                }
            }
        }

        private void CloseBuildingPopup()
        {
            _identifyRequest++;
            if (_buildingPopupLayer is not null)
            {
                _buildingPopupLayer.PropertyChanged -= OnBuildingPopupLayerPropertyChanged;
                _buildingPopupLayer = null;
            }

            BuildingPopup = null;
        }

        private void OnBuildingPopupLayerPropertyChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(Layer.IsVisible) && _buildingPopupLayer?.IsVisible == false)
            {
                CloseBuildingPopup();
            }
        }

        private bool CanZoom() => Map is not null;

        private Task ZoomAsync(double scaleMultiplier) =>
            GetService<IMapNavigationService>()?.ZoomAsync(scaleMultiplier) ?? Task.CompletedTask;
    }
}
