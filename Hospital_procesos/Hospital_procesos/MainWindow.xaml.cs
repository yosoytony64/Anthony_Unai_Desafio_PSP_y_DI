using System.ComponentModel;
using System.Windows;
using Hospital_procesos.ViewModels;

namespace Hospital_procesos
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
        }

        // Cierre ordenado de la aplicación y liberación del servidor Named Pipe
        protected override async void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);

            if (_viewModel != null)
            {
                await _viewModel.DetenerServidorAsync();
            }
        }
    }
}
