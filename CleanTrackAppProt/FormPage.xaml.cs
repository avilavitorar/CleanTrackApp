using CleanTrackAppProt.Model;
using Microsoft.Maui.Storage;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Serialization;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;




namespace CleanTrackAppProt;


public partial class FormPage : ContentPage
{
    // Criamos um HttpClient estático para economizar recursos do tablet
    private static readonly HttpClient _httpClient = new HttpClient();

    // Variáveis para armazenar o estado da operação (Máquina de Estados)

    // Timer variables
    private IDispatcherTimer _countdownTimer;
    private int _remainingSeconds = 10;
    private bool _isTimerPaused = false;

    private string _userBarcode = "";
    private string _deviceBarcode = "";
    private string _operationBarcode = "";

    private bool _isProcessingBarcode = false;



    public FormPage()
    {
        InitializeComponent();


        barcodeReader.Options = new BarcodeReaderOptions
        {
            AutoRotate = true,
            TryHarder = true,
            TryInverted = true,
            //DelayBetweenAnalyzingFrames = 100,
            //DelayBetweenContinuousScans = 500,
            Formats = BarcodeFormat.QrCode
                   | BarcodeFormat.Code128
                   | BarcodeFormat.Code39
                   | BarcodeFormat.Ean13
                   | BarcodeFormat.Ean8
                   | BarcodeFormat.UpcA
                   | BarcodeFormat.UpcE
                   | BarcodeFormat.DataMatrix
                   | BarcodeFormat.Pdf417
                   | BarcodeFormat.Aztec
        };

        // Setup countdown timer
        _countdownTimer = Dispatcher.CreateTimer();
        _countdownTimer.Interval = TimeSpan.FromSeconds(1);
        _countdownTimer.Tick += OnCountdownTick;
    }

    private async void OnBarcodeCompleted(object sender, EventArgs e)
    {
        string code = InputBarcode.Text;
        if (string.IsNullOrWhiteSpace(code)) return;

        InputBarcode.Text = ""; // Limpa para a próxima leitura
        await ProcessarLeitura(code);
    }

    private async Task BuscarStatusDispositivo(string barcode)
    {
        try
        {
            // Criamos o objeto de requisição baseado na model CmdGetDeviceStatus
            var req = new CmdGetDeviceStatus { DeviceBarcode = barcode };

            var status = await PostXmlAsync<CmdGetDeviceStatusResponse>("GetDeviceStatus",
                req); // ajuste para sua chamada real

            if (status == null) return;

            // Atualiza UI na MainThread
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    // Exemplo de atualizações — ajuste para seu caso real
                    if (status.Status == "disponivel")
                    {
                        FrameDispositivo.Stroke = Color.FromArgb("#34C759");
                        LblDispositivo.Text = $"DISPOSITIVO: {status.Description} - Disponível";
                    }
                    else
                    {
                        FrameDispositivo.Stroke = Color.FromArgb("#FF0000");
                        LblDispositivo.Text = $"DISPOSITIVO: {status.Description} - Indisponível";
                    }
                }
                catch (Exception innerEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Erro UI BuscarStatus: {innerEx.Message}");
                }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erro BuscarStatus: {ex.Message}");
        }
    }



 

    private async Task ProcessarLeitura(string barcode)
    {
        try
        {
            var info = await PostXmlAsync<CmdGetInfoFromBarcodeResponse>("AcceptMessage",
                new CmdGetInfoFromBarcode { Barcode = barcode });

            if (info == null || !info.Successed)
                return;

            // Toda UI atualizada DEVE estar na MainThread
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    switch (info.BarcodeType)
                    {
                        case BarcodeTypes.Operator:
                            _userBarcode = barcode;
                            LblOperador.Text = $"OPERADOR: {info.Description}";
                            //FrameOperador.BorderColor = Colors.Green;
                            FrameOperador.Stroke = Color.FromArgb("#34C759");
                            break;

                        case BarcodeTypes.Device:
                            _deviceBarcode = barcode;
                            LblDispositivo.Text = $"DISPOSITIVO: {info.Description}";
                            //FrameDispositivo.BorderColor = Colors.Green;
                            FrameDispositivo.Stroke = Color.FromArgb("#34C759");
                            break;

                        case BarcodeTypes.Operation:
                            _operationBarcode = barcode;
                            LblOperacao.Text = $"OPERAÇÃO: {info.Description}";
                            //FrameOperacao.BorderColor = Colors.Green;
                            FrameOperacao.Stroke = Color.FromArgb("#34C759");
                            break;
                    }

                    // Busca status (se for Device)
                    if (info.BarcodeType == BarcodeTypes.Device)
                    {
                        _ = BuscarStatusDispositivo(barcode);
                    }

                    

                    // Verifica se fechou o trio
                    if (!string.IsNullOrEmpty(_userBarcode)
                        && !string.IsNullOrEmpty(_deviceBarcode)
                        && !string.IsNullOrEmpty(_operationBarcode))
                    {
                        
                        _ = FinalizarSetStatus();
                    }
                    else
                    {
                        IniciarContador();
                    }

                    
                }
                catch (Exception innerEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Erro UI: {innerEx.Message}");
                }
            });
        }
        catch (Exception ex)
        {
            await DisplayAlert("Erro", ex.Message, "OK");
        }
    }


    private async Task FinalizarSetStatus()
    {
        PararContador();

        var cmd = new CmdSetDeviceStatus
        {
            UserBarcode = _userBarcode,
            DeviceBarcode = _deviceBarcode,
            OperationBarcode = _operationBarcode
        };

        var res = await PostXmlAsync<Response>("AcceptMessage", cmd);
        FrameResultado.IsVisible = true;
        if (res.Successed)
        {
            
            MostrarResultado("SUCESSO: ATUALIZADO", Colors.Green);
        }
        else
        {
            
            MostrarResultado($"ERRO: {res.ErrorMessage}", Colors.Red);
        }

        await Task.Delay(3000);
        ResetForm();
    }


    private async Task<T> PostXmlAsync<T>(string endpoint, object requestObj)
    {
        try
        {
            string baseUrl = Preferences.Default.Get("endpoint_url", "");
            // Garante que a URL termine corretamente
            if (!baseUrl.EndsWith("/")) baseUrl += "/";
            string url = $"{baseUrl}{endpoint}";

            // 1. Configura a serialização para usar os Namespaces XSI e XSD (Idêntico ao seu exemplo)
            var namespaces = new XmlSerializerNamespaces();
            namespaces.Add("xsi", "http://www.w3.org/2001/XMLSchema-instance");
            namespaces.Add("xsd", "http://www.w3.org/2001/XMLSchema");

            var serializer = new XmlSerializer(requestObj.GetType());

            using var sw = new Utf8StringWriter(); // Usando helper para garantir UTF-8
            using var writer = XmlWriter.Create(sw, new XmlWriterSettings { Indent = false });

            serializer.Serialize(writer, requestObj, namespaces);
            string xml = sw.ToString();

            // LOG para você ver no console se o XML ficou igual ao do Postman
            System.Diagnostics.Debug.WriteLine("XML GERADO: " + xml);

            var content = new StringContent(xml, Encoding.UTF8, "application/xml");

            var response = await _httpClient.PostAsync(url, content);


            if (response.IsSuccessStatusCode)
            {
                var responseXml = await response.Content.ReadAsStringAsync();
                using var reader = new StringReader(responseXml);
                var resSerializer = new XmlSerializer(typeof(T));
                return (T)resSerializer.Deserialize(reader);
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"Erro no Servidor: {response.StatusCode}");
                return default;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erro PostXml: {ex.Message}");
            throw;
        }
    }

    // Helper necessário porque o StringWriter padrão do C# usa UTF-16
    public class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
    }

    private void ResetForm()
    {

        //// Para o timer
        //PararContador();
        //FrameContador.IsVisible = false;
        //LblContador.IsVisible = false;

        //// Limpa variáveis
        //_userBarcode = "";
        //_deviceBarcode = "";
        //_operationBarcode = "";

        //// Reseta labels
        //LblOperador.Text = "OPERADOR";
        //LblDispositivo.Text = "ITEM";
        //LblOperacao.Text = "OPERAÇÃO";
        //LblStatusAtual.Text = "";
        //InputBarcode.Text = "";

        //// Reseta cores dos frames
        //FrameOperador.BorderColor = Colors.Gray;
        //FrameDispositivo.BorderColor = Colors.Gray;
        //FrameOperacao.BorderColor = Colors.Gray;

        //// Esconde resultado
        //FrameResultado.IsVisible = false;



        //// Foco no campo de texto
        //InputBarcode?.Focus();


        ABRIR_CameraOverlay?.Cancel();
        PararContador();

        _userBarcode = "";
        _deviceBarcode = "";
        _operationBarcode = "";

        LblOperador.Text = "OPERADOR";
        LblOperacao.Text = "OPERAÇÃO";
        LblDispositivo.Text = "ITEM";
        LblStatusAtual.Text = "";

        // Reseta cores dos cards (borda cinza)
        FrameOperador.Stroke = Color.FromArgb("#D1D1D6");
        FrameDispositivo.Stroke = Color.FromArgb("#D1D1D6");
        FrameOperacao.Stroke = Color.FromArgb("#D1D1D6");

        InputBarcode.Text = "";
        FrameResultado.IsVisible = false;
        TimerContainer.IsVisible = false;
        FrameResultadoContainer.IsVisible = false;

        CircleTimer.Scale = 1.0;
        CircleTimer.Opacity = 1.0;

        InputBarcode?.Focus();
    }

    private void MostrarResultado(string msg, Color cor)
    {
        FrameResultado.IsVisible = true;
        FrameResultado.BackgroundColor = cor;
        LblMensagemResultado.Text = msg;
        
    }

    //private async void OnBarcodesDetected(object sender, BarcodeDetectionEventArgs e)
    //{
    //    // Pega o primeiro código detectado
    //    var firstBarcode = e.Results?.FirstOrDefault();
    //    if (firstBarcode == null) return;

    //    // 1. Para a detecção para não ler o mesmo código 100 vezes
    //    Dispatcher.Dispatch(async () =>
    //    {
    //        barcodeReader.IsDetecting = false;
    //        CameraOverlay.IsVisible = false;

    //        // 2. Feedback: Vibração e/ou Som
    //        HapticFeedback.Default.Perform(HapticFeedbackType.LongPress);
    //        // Se quiser som, pode usar: CrossMediaManager.Current.Play("beep.mp3");

    //        // 3. Preenche o campo e executa a consulta
    //        InputBarcode.Text = firstBarcode.Value;
    //        await ProcessarLeitura(firstBarcode.Value);
    //    });
    //}

    //private bool _isProcessingBarcode = false;

    private void OnBarcodesDetected(object sender, BarcodeDetectionEventArgs e)
    {
        // ⛔ Impede execução concorrente
        if (_isProcessingBarcode) return;
        _isProcessingBarcode = true;

        var firstBarcode = e.Results?.FirstOrDefault();
        if (firstBarcode == null)
        {
            _isProcessingBarcode = false;
            return;
        }

        // ✅ TUDO que toca na UI vai dentro do MainThread
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                // Desliga câmera e overlay
                barcodeReader.IsDetecting = false;
                CameraOverlay.IsVisible = false;

                // Feedback
                HapticFeedback.Default.Perform(HapticFeedbackType.LongPress);

                // Preenche campo
                if (InputBarcode != null)
                    InputBarcode.Text = firstBarcode.Value;

                // Chama o processamento — ele também terá dispatch interno
                await ProcessarLeitura(firstBarcode.Value);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erro no MainThread: {ex.Message}");
            }
            finally
            {
                _isProcessingBarcode = false;
            }
        });
    }

    //private void OnCameraClicked(object sender, EventArgs e)
    //{
    //    CameraOverlay.IsVisible = true;
    //    barcodeReader.IsDetecting = true;
    //}

    private async void OnCameraClicked(object sender, EventArgs e)
    {
        PausarContador();

        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.Camera>();
        }

        if (status == PermissionStatus.Granted)
        {
            CameraOverlay.IsVisible = true;
            barcodeReader.IsDetecting = true;
        }
        else
        {
            await DisplayAlert("Erro", "Precisa de dar permissão à câmara para ler códigos.", "OK");
        }
    }

    private void OnCloseCameraClicked(object sender, EventArgs e)
    {
        // 1. Esconde a camada da câmera
        CameraOverlay.IsVisible = false;

        // 2. Desliga o sensor para economizar processamento e bateria
        barcodeReader.IsDetecting = false;

        // 3. Garante que o foco volte para o campo de texto principal
        InputBarcode.Focus();

        RetomarContador();
    }

    // ==================== COUNTDOWN TIMER ====================

    //private void IniciarContador()
    //{
    //    _remainingSeconds = 10;
    //    _isTimerPaused = false;

    //    MainThread.BeginInvokeOnMainThread(() =>
    //    {
    //        // Mostra o container e o timer
    //        FrameResultadoContainer.IsVisible = true;
    //        FrameResultado.IsVisible = false;
    //        TimerContainer.IsVisible = true;

    //        LblContador.Text = "⏱ 10";
    //        CircleTimer.BackgroundColor = Color.FromArgb("#E8F5E9"); // verde claro
    //        LblContador.TextColor = Color.FromArgb("#2E7D32");       // verde escuro

    //        // Animação de escala na entrada
    //        CircleTimer.Scale = 0.5;
    //        CircleTimer.FadeTo(1, 200);
    //        CircleTimer.ScaleTo(1, 300, Easing.SpringOut);
    //    });

    //    _countdownTimer.Stop();
    //    _countdownTimer.Start();
    //}

    private void IniciarContador()
    {
        _remainingSeconds = 10;
        _isTimerPaused = false;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            FrameResultadoContainer.IsVisible = true;
            TimerContainer.IsVisible = true;
            FrameResultado.IsVisible = false;

            CircleTimer.BackgroundColor = Color.FromArgb("#E8F5E9");
            LblContador.Text = "⏱";
            // Assumindo que você adicionou x:Name="LblContadorNumero" para o "10"
            // ou usa LblContador com duas linhas
        });

        _countdownTimer.Stop();
        _countdownTimer.Start();
    }

    private void PararContador()
    {
        _countdownTimer.Stop();
        _isTimerPaused = false;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            TimerContainer.IsVisible = false;
            FrameResultado.IsVisible = false;
            //FrameResultadoContainer.IsVisible = false;

        });
    }

    private void PausarContador()
    {
        if (_countdownTimer.IsRunning)
        {
            _countdownTimer.Stop();
            _isTimerPaused = true;
        }
    }

    private void RetomarContador()
    {
        if (_isTimerPaused && _remainingSeconds > 0)
        {
            _isTimerPaused = false;
            _countdownTimer.Start();
        }
    }

    // Animator cancellation token
    private CancellationTokenSource ABRIR_CameraOverlay;

    private void OnCountdownTick(object sender, EventArgs e)
    {
        _remainingSeconds--;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            ABRIR_CameraOverlay?.Cancel();
            ABRIR_CameraOverlay = new CancellationTokenSource();
            var token = ABRIR_CameraOverlay.Token;

            try
            {
                LblContador.Text = $"⏱ {_remainingSeconds}";

                // Muda cor conforme o tempo
                if (_remainingSeconds <= 3)
                {
                    // Vermelho + pulse
                    CircleTimer.BackgroundColor = Color.FromArgb("#FFEBEE");
                    LblContador.TextColor = Color.FromArgb("#C62828");
                    await CircleTimer.ScaleTo(1.08, 150, Easing.SpringIn);
                    if (!token.IsCancellationRequested)
                        await CircleTimer.ScaleTo(1.0, 150, Easing.SpringOut);
                }
                else if (_remainingSeconds <= 5)
                {
                    // Laranja
                    CircleTimer.BackgroundColor = Color.FromArgb("#FFF3E0");
                    LblContador.TextColor = Color.FromArgb("#E65100");
                }
                else
                {
                    // Verde
                    CircleTimer.BackgroundColor = Color.FromArgb("#E8F5E9");
                    LblContador.TextColor = Color.FromArgb("#2E7D32");
                }
            }
            catch (TaskCanceledException) { }
        });

        if (_remainingSeconds <= 0)
        {
            _countdownTimer.Stop();
            _isTimerPaused = false;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                // Pequena animação de fade out antes de resetar
                CircleTimer.FadeTo(0, 300).ContinueWith(_ =>
                {
                    MainThread.BeginInvokeOnMainThread(() => ResetForm());
                });
            });
        }
    }




}
