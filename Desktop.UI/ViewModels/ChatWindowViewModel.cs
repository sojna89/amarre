using Avalonia.Controls;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using Remotely.Desktop.Shared.Reactive;
using Microsoft.Extensions.DependencyInjection;
using Remotely.Shared.Models;
using Remotely.Desktop.Shared.Services;
using Avalonia.Data.Converters;

namespace Remotely.Desktop.UI.ViewModels;

public interface IChatWindowViewModel : IBrandedViewModelBase
{
    ObservableCollection<ChatMessage> ChatMessages { get; }
    string ChatSessionHeader { get; }
    ICommand CloseCommand { get; }
    string InputText { get; set; }
    ICommand MinimizeCommand { get; }
    string OrganizationName { get; set; }
    string SenderName { get; set; }

    Task SendChatMessage();
}

public class ChatWindowViewModel : BrandedViewModelBase, IChatWindowViewModel
{
    private readonly StreamWriter? _streamWriter;

    [ActivatorUtilitiesConstructor]
    public ChatWindowViewModel(
        StreamWriter streamWriter,
        string organizationName,
        IBrandingProvider brandingProvider,
        IUiDispatcher dispatcher,
        ILogger<ChatWindowViewModel> logger)
        : base(brandingProvider, dispatcher, logger)
    {
        _streamWriter = streamWriter;
        if (!string.IsNullOrWhiteSpace(organizationName))
        {
            OrganizationName = organizationName;
        }
        CloseCommand = new RelayCommand<Window>(CloseWindow);
        MinimizeCommand = new RelayCommand<Window>(MinimizeWindow);
    }


    public ObservableCollection<ChatMessage> ChatMessages { get; } = new ObservableCollection<ChatMessage>();

    /// <summary>
    /// Message écrit ici (affiché « Vous », en couleur) : repéré par son type, le nom traduit pouvant varier.
    /// </summary>
    public static IValueConverter IsOwnMessage { get; } = new FuncValueConverter<object?, bool>(message => message is OwnChatMessage);

    public string ChatSessionHeader => DesktopText.Get("desktop.chat.header", new { organization = OrganizationName });

    public ICommand CloseCommand { get; }

    public string InputText
    {
        get => Get<string>() ?? string.Empty;
        set => Set(value);
    }

    public ICommand MinimizeCommand { get; }

    public string OrganizationName
    {
        get => Get<string>() ?? DesktopText.Get("desktop.common.defaultOrganization");
        set
        {
            Set(value);
            NotifyPropertyChanged(nameof(ChatSessionHeader));
        }
    }

    public string SenderName
    {
        get => Get<string>() ?? DesktopText.Get("desktop.common.defaultRequester");
        set => Set(value);
    }

    public async Task SendChatMessage()
    {
        if (string.IsNullOrWhiteSpace(InputText) ||
            _streamWriter is null)
        {
            return;
        }

        try
        {
            var chatMessage = new OwnChatMessage(string.Empty, InputText);
            InputText = string.Empty;
            await _streamWriter.WriteLineAsync(JsonSerializer.Serialize(chatMessage));
            await _streamWriter.FlushAsync();
            chatMessage.SenderName = DesktopText.Get("desktop.chat.you");
            ChatMessages.Add(chatMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending chat message");
        }
    }

    private void CloseWindow(Window? obj)
    {
        obj?.Close();
    }

    private void MinimizeWindow(Window? obj)
    {
        if (obj is not null)
        {
            obj.WindowState = WindowState.Minimized;
        }
    }
}

/// <summary>
/// Message envoyé depuis ce poste (voir <see cref="ChatWindowViewModel.IsOwnMessage"/>).
/// </summary>
public sealed class OwnChatMessage(string senderName, string message) : ChatMessage(senderName, message);
