using Microsoft.Maui.Storage; // Necessário para o Preferences

namespace CleanTrackAppProt;

public partial class ConfigPage : ContentPage
{
    public ConfigPage()
    {
        InitializeComponent();

        // Ao abrir a tela, tenta carregar o que já foi salvo
        string endpointSalvo = Preferences.Default.Get("endpoint_url", string.Empty);
        EntradaEndpoint.Text = endpointSalvo;
    }

    private async void OnSalvarClicked(object sender, EventArgs e)
    {
        string url = EntradaEndpoint.Text;

        if (!string.IsNullOrWhiteSpace(url))
        {
            // Salva o valor permanentemente
            Preferences.Default.Set("endpoint_url", url);

            await DisplayAlert("Sucesso", "Configurações salvas!", "OK");

            // Fecha a tela e volta para a anterior
            await Navigation.PopAsync();
        }
        else
        {
            await DisplayAlert("Erro", "Por favor, insira uma URL válida.", "OK");
        }
    }
}