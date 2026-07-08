using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace AOKurulum.ViewModels
{
    public class CreatorDesignerStatusViewModel : INotifyPropertyChanged
    {
        private string selectionText = "Seçim: 1 bileşen";
        private string centerCounterText = "Merkez Sayaç | Sol: 0  Sağ: 0  Üst: 0  Alt: 0";
        private bool showCanvasCenterGuides = true;
        private bool clickToCenterMode;

        public event PropertyChangedEventHandler PropertyChanged;
        public event Action CenterSelectionRequested;
        public event Action SelectAllRequested;
        public event Action ClearSelectionRequested;
        public event Action AlignLeftRequested;
        public event Action AlignRightRequested;
        public event Action AlignTopRequested;
        public event Action AlignBottomRequested;
        public event Action AlignCenterXRequested;
        public event Action AlignCenterYRequested;
        public event Action DistributeHorizontalRequested;
        public event Action DistributeVerticalRequested;

        public ICommand CenterSelectionCommand { get; }
        public ICommand SelectAllCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand AlignLeftCommand { get; }
        public ICommand AlignRightCommand { get; }
        public ICommand AlignTopCommand { get; }
        public ICommand AlignBottomCommand { get; }
        public ICommand AlignCenterXCommand { get; }
        public ICommand AlignCenterYCommand { get; }
        public ICommand DistributeHorizontalCommand { get; }
        public ICommand DistributeVerticalCommand { get; }

        public CreatorDesignerStatusViewModel()
        {
            CenterSelectionCommand = new RelayCommand(_ => CenterSelectionRequested?.Invoke());
            SelectAllCommand = new RelayCommand(_ => SelectAllRequested?.Invoke());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelectionRequested?.Invoke());
            AlignLeftCommand = new RelayCommand(_ => AlignLeftRequested?.Invoke());
            AlignRightCommand = new RelayCommand(_ => AlignRightRequested?.Invoke());
            AlignTopCommand = new RelayCommand(_ => AlignTopRequested?.Invoke());
            AlignBottomCommand = new RelayCommand(_ => AlignBottomRequested?.Invoke());
            AlignCenterXCommand = new RelayCommand(_ => AlignCenterXRequested?.Invoke());
            AlignCenterYCommand = new RelayCommand(_ => AlignCenterYRequested?.Invoke());
            DistributeHorizontalCommand = new RelayCommand(_ => DistributeHorizontalRequested?.Invoke());
            DistributeVerticalCommand = new RelayCommand(_ => DistributeVerticalRequested?.Invoke());
        }

        public string SelectionText
        {
            get => selectionText;
            set => SetField(ref selectionText, value);
        }

        public string CenterCounterText
        {
            get => centerCounterText;
            set => SetField(ref centerCounterText, value);
        }

        public bool ShowCanvasCenterGuides
        {
            get => showCanvasCenterGuides;
            set => SetField(ref showCanvasCenterGuides, value);
        }

        public bool ClickToCenterMode
        {
            get => clickToCenterMode;
            set => SetField(ref clickToCenterMode, value);
        }

        private void SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            if (Equals(field, value))
                return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
