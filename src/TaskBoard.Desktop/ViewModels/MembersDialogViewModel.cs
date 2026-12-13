using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Core.Permissions;
using TaskBoard.Desktop.Services;

namespace TaskBoard.Desktop.ViewModels;

public sealed record RoleOption(BoardRole Role, string Label);

public sealed partial class MembersDialogViewModel : ObservableObject
{
    private readonly TaskBoardApiClient _api;
    private readonly IClipboardService _clipboard;
    private readonly IToastService _toasts;
    private readonly IDialogService _dialogs;
    private readonly Action _close;

    public MembersDialogViewModel(
        string boardId,
        string boardTitle,
        BoardRole myRole,
        string currentUserId,
        IReadOnlyList<MemberDto> members,
        TaskBoardApiClient api,
        IClipboardService clipboard,
        IToastService toasts,
        IDialogService dialogs,
        Action close)
    {
        BoardId = boardId;
        BoardTitle = boardTitle;
        MyRole = myRole;
        CurrentUserId = currentUserId;
        _api = api;
        _clipboard = clipboard;
        _toasts = toasts;
        _dialogs = dialogs;
        _close = close;

        foreach (var member in members)
        {
            Members.Add(member);
        }

        SelectedInviteRole = InviteRoles[1];
    }

    public string BoardId { get; }

    public string BoardTitle { get; }

    public BoardRole MyRole { get; private set; }

    public string CurrentUserId { get; }

    public bool CanManage => BoardPermissions.Can(MyRole, BoardAction.ManageMembers);

    public bool CanInvite => BoardPermissions.Can(MyRole, BoardAction.Invite);

    public bool CanAssignAdmin => BoardPermissions.Can(MyRole, BoardAction.AssignAdmin);

    public ObservableCollection<MemberDto> Members { get; } = [];

    public ObservableCollection<InviteDto> Invites { get; } = [];

    public IReadOnlyList<RoleOption> InviteRoles { get; } =
    [
        new(BoardRole.ADMIN, "администратор"),
        new(BoardRole.EDITOR, "редактор"),
        new(BoardRole.VIEWER, "наблюдатель"),
    ];

    [ObservableProperty]
    private RoleOption selectedInviteRole;

    [ObservableProperty]
    private string inviteEmail = string.Empty;

    [ObservableProperty]
    private bool hasInvites;

    [ObservableProperty]
    private bool isLoadingInvites;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? status;

    [ObservableProperty]
    private bool isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);

    public async Task InitializeAsync()
    {
        if (!CanInvite)
        {
            return;
        }

        IsLoadingInvites = true;
        try
        {
            await ReloadInvitesAsync();
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsLoadingInvites = false;
        }
    }

    public void SyncMembers(IReadOnlyList<MemberDto> members)
    {
        Members.Clear();
        foreach (var member in members)
        {
            Members.Add(member);
        }
    }

    public void UpdateMyRole(BoardRole role)
    {
        if (MyRole == role) return;
        MyRole = role;
        OnPropertyChanged(nameof(CanManage));
        OnPropertyChanged(nameof(CanInvite));
        OnPropertyChanged(nameof(CanAssignAdmin));
    }

    [RelayCommand]
    private async Task SetViewerAsync(MemberDto member) => await ChangeRoleAsync(member, BoardRole.VIEWER);

    [RelayCommand]
    private async Task SetEditorAsync(MemberDto member) => await ChangeRoleAsync(member, BoardRole.EDITOR);

    [RelayCommand]
    private async Task SetAdminAsync(MemberDto member) => await ChangeRoleAsync(member, BoardRole.ADMIN);

    private async Task ChangeRoleAsync(MemberDto member, BoardRole role)
    {
        if (!CanManage || member.Role == role)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            var response = await _api.UpdateMemberAsync(BoardId, member.Id, role);
            var index = Members.IndexOf(member);
            if (index >= 0)
            {
                Members[index] = response.Member;
            }

            Status = $"Роль «{member.Name}»: {RoleLabel(role)}";
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RemoveMemberAsync(MemberDto member)
    {
        if (!CanManage ||
            !_dialogs.Confirm(
                "Участники",
                $"Удалить «{member.Name}» из доски?\n\nСсылка, по которой он вступил, будет отозвана."))
        {
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            await _api.RemoveMemberAsync(BoardId, member.Id);
            Members.Remove(member);
            Status = $"«{member.Name}» удалён из доски";
            if (CanInvite)
            {
                await ReloadInvitesAsync();
            }
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CreateInviteAsync()
    {
        if (!CanInvite)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        var email = InviteEmail.Trim();
        try
        {
            var response = await _api.CreateInviteAsync(
                BoardId,
                new CreateInviteRequest(SelectedInviteRole.Role, string.IsNullOrWhiteSpace(email) ? null : email));

            Invites.Add(response.Invite);
            HasInvites = true;
            InviteEmail = string.Empty;

            if (!string.IsNullOrWhiteSpace(email) && !response.EmailSent)
            {
                Error = "Ссылка создана, но письмо не отправлено — скопируйте её и отправьте вручную.";
            }
            else
            {
                Status = string.IsNullOrWhiteSpace(email)
                    ? "Ссылка создана"
                    : $"Приглашение отправлено на {email}";
                if (string.IsNullOrWhiteSpace(email))
                {
                    _toasts.Show("Ссылка-приглашение создана", ToastKind.Success);
                }
            }
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CopyInvite(InviteDto invite)
    {
        try
        {
            _clipboard.SetText(LinkFor(invite));
            Status = "Ссылка скопирована";
            _toasts.Show("Ссылка скопирована", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task RevokeInviteAsync(InviteDto invite)
    {
        if (!CanInvite)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            var response = await _api.RevokeInviteAsync(invite.Id);
            var index = Invites.IndexOf(invite);
            if (index >= 0)
            {
                Invites[index] = response.Invite;
            }

            Status = "Ссылка отозвана";
            _toasts.Show("Ссылка отозвана", ToastKind.Info);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Close() => _close();

    private async Task ReloadInvitesAsync()
    {
        var response = await _api.GetInvitesAsync(BoardId);
        Invites.Clear();
        foreach (var invite in response.Invites)
        {
            Invites.Add(invite);
        }

        HasInvites = Invites.Count > 0;
    }

    private string LinkFor(InviteDto invite)
        => new Uri(_api.BaseUri, $"join/{Uri.EscapeDataString(invite.Token)}").ToString();

    private static string RoleLabel(BoardRole role) => role switch
    {
        BoardRole.OWNER => "владелец",
        BoardRole.ADMIN => "администратор",
        BoardRole.EDITOR => "редактор",
        BoardRole.VIEWER => "наблюдатель",
        _ => string.Empty,
    };
}
