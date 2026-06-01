using Microsoft.Extensions.DependencyInjection;

namespace CleanTrackAppProt
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();

            // Isso permite que você use o comando "PushAsync" para navegar entre telas
            MainPage = new NavigationPage(new MainPage());
        }

        //protected override Window CreateWindow(IActivationState? activationState)
        //{
        //    return new Window(new AppShell());
        //}
    }
}