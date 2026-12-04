using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Remotely.Server.Components.ModalContents;
using Remotely.Server.Services;
using Remotely.Shared.Entities;
using Remotely.Shared.ViewModels;
using System.Text;
using System.Text.Encodings.Web;
using Remotely.Server.Services.Localization;

namespace Remotely.Server.Components.Pages;

public partial class ManageOrganization : AuthComponentBase
{
    private readonly List<DeviceGroup> _deviceGroups = new();
    private readonly List<InviteLink> _invites = new();
    private readonly List<RemotelyUser> _orgUsers = new();
    private bool _inviteAsAdmin;
    private string _inviteEmail = string.Empty;
    private bool _isLoading = true;
    private string _newDeviceGroupName = string.Empty;
    private Organization? _organization;
    private string _selectedDeviceGroupId = string.Empty;

    [Inject]
    private IDataService DataService { get; set; } = null!;

    [Inject]
    private IEmailSenderEx EmailSender { get; set; } = null!;

    [Inject]
    private IJsInterop JsInterop { get; set; } = null!;

    [Inject]
    private IModalService ModalService { get; set; } = null!;

    [Inject]
    private NavigationManager NavManager { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;
    [Inject]
    private UserManager<RemotelyUser> UserManager { get; set; } = null!;


    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        await RefreshData();

        _isLoading = false;
    }

    private async Task CreateNewDeviceGroup()
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_newDeviceGroupName))
        {
            return;
        }

        var deviceGroup = new DeviceGroup()
        {
            Name = _newDeviceGroupName
        };

        var result = await DataService.AddDeviceGroup(User.OrganizationID, deviceGroup);
        if (!result.IsSuccess)
        {
            ToastService.ShowToast(result.Reason, classString: "bg-danger");
            return;
        }

        ToastService.ShowToast(L["organization.toast.groupCreated"]);
        _deviceGroups.Add(deviceGroup);
        _newDeviceGroupName = string.Empty;
    }

    private void DefaultOrgCheckChanged(ChangeEventArgs args)
    {
        if (_organization is null)
        {
            return;
        }

        EnsureUserSet();

        if (!User.IsServerAdmin)
        {
            return;
        }

        if (args.Value is not bool isDefault)
        {
            return;
        }

        DataService.SetIsDefaultOrganization(_organization.ID, isDefault);
        ToastService.ShowToast(L["organization.toast.defaultOrgSet"]);
    }

    private async Task DeleteInvite(InviteLink invite)
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        var result = await JsInterop.Confirm(L["organization.invites.confirmDelete"]);
        if (!result)
        {
            return;
        }

        await DataService.DeleteInvite(User.OrganizationID, invite.ID);
        _invites.RemoveAll(x => x.ID == invite.ID);
        ToastService.ShowToast(L["organization.toast.inviteDeleted"]);
    }

    private async Task DeleteSelectedDeviceGroup()
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedDeviceGroupId))
        {
            return;
        }

        var selectedGroup = _deviceGroups.Find(x => x.ID == _selectedDeviceGroupId);
        if (selectedGroup?.IsDefault == true)
        {
            ToastService.ShowToast(
                L["organization.groups.cannotDeleteDefault", new { name = selectedGroup.Name }],
                classString: "bg-warning");
            return;
        }

        var result = await JsInterop.Confirm(L["organization.groups.confirmDelete"]);
        if (!result)
        {
            return;
        }

        var deleteResult = await DataService.DeleteDeviceGroup(User.OrganizationID, _selectedDeviceGroupId);
        if (!deleteResult.IsSuccess)
        {
            ToastService.ShowToast(deleteResult.Reason, classString: "bg-danger");
            return;
        }

        _deviceGroups.RemoveAll(x => x.ID == _selectedDeviceGroupId);
        _selectedDeviceGroupId = string.Empty;
    }

    private async Task DeleteUser(RemotelyUser user)
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (User.Id == user.Id)
        {
            ToastService.ShowToast("Impossible de supprimer votre propre compte.", classString: "bg-warning");
            return;
        }

        if (!CanManage(user))
        {
            return;
        }

        var result = await JsInterop.Confirm(L["organization.users.confirmDelete"]);
        if (!result)
        {
            return;
        }

        await DataService.DeleteUser(User.OrganizationID, user.Id);
        _orgUsers.RemoveAll(x => x.Id == user.Id);
        ToastService.ShowToast(L["organization.toast.userDeleted"]);
    }

    private async Task EditDeviceGroups(RemotelyUser user)
    {
        void editDeviceGroupsModal(RenderTreeBuilder builder)
        {
            var deviceGroups = DataService.GetDeviceGroupsForOrganization(user.OrganizationID);

            builder.OpenComponent<EditDeviceGroup>(0);
            builder.AddAttribute(1, EditDeviceGroup.EditUserPropName, user);
            builder.AddAttribute(2, EditDeviceGroup.DeviceGroupsPropName, deviceGroups);
            builder.CloseComponent();
        }
        await ModalService.ShowModal(L["organization.groups.title"], editDeviceGroupsModal);
    }

    private async Task EvaluateInviteInputKeypress(KeyboardEventArgs args)
    {
        if (args.Key.Equals("Enter", StringComparison.OrdinalIgnoreCase))
        {
            await SendInvite();
        }
    }

    private async Task EvaluateNewDeviceGroupKeyPress(KeyboardEventArgs args)
    {
        if (args.Key.Equals("Enter", StringComparison.OrdinalIgnoreCase))
        {
            await CreateNewDeviceGroup();
        }
    }
    private void OrganizationNameChanged(ChangeEventArgs args)
    {
        if (_organization is null)
        {
            return;
        }

        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (args.Value is not string newName)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        if (newName.Length > 25)
        {
            ToastService.ShowToast(L["organization.toast.nameTooLong"],
                classString: "bg-warning");
            return;
        }

        DataService.UpdateOrganizationName(_organization.ID, newName);
        _organization.OrganizationName = newName;
        ToastService.ShowToast(L["organization.toast.nameChanged"]);
    }

    private async Task RefreshData()
    {
        EnsureUserSet();

        var orgResult = await DataService.GetOrganizationByUserName(UserName);
        if (!orgResult.IsSuccess)
        {
            ToastService.ShowToast2(orgResult.Reason, Enums.ToastType.Warning);
            return;
        }

        _organization = orgResult.Value;
        _orgUsers.Clear();
        _invites.Clear();
        _deviceGroups.Clear();

        _invites.AddRange(DataService.GetAllInviteLinks(User.OrganizationID).OrderBy(x => x.InvitedUser));
        _deviceGroups.AddRange(DataService.GetDeviceGroups(UserName).OrderBy(x => x.Name));
        var orgUsers = await DataService.GetAllUsersInOrganization(User.OrganizationID);
        _orgUsers.AddRange(orgUsers.OrderBy(x => x.UserName));
    }
    // A server admin account can only be changed by a server admin.
    private bool CanManage(RemotelyUser target)
    {
        EnsureUserSet();

        if (!target.IsServerAdmin || User.IsServerAdmin)
        {
            return true;
        }
        ToastService.ShowToast("Seul un administrateur du serveur peut modifier le compte d'un administrateur du serveur.", classString: "bg-warning");
        return false;
    }

    private async Task ResetPassword(RemotelyUser user)
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (!CanManage(user))
        {
            return;
        }

        var code = await UserManager.GeneratePasswordResetTokenAsync(user);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        var resetUrl = $"{NavManager.BaseUri}Account/ResetPassword?code={code}";

        static string E(string value) => HtmlEncoder.Default.Encode(value);
        var linkLabel = L.Label("organization.resetPassword.link");
        var help = L["organization.resetPassword.help"].Value;
        await ModalService.ShowModal(L["organization.resetPassword.title"], builder =>
        {
            builder.AddMarkupContent(0, $@"<div class=""mb-3"">{E(linkLabel)}</div>
                    <input readonly value=""{resetUrl}"" class=""form-control"" /> 
                    <div class=""mt-3"">{E(help)}</div>");
        });
    }

    private async Task SendInvite()
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (!DataService.DoesUserExist(_inviteEmail))
        {
            var result = await DataService.CreateUser(_inviteEmail, _inviteAsAdmin, User.OrganizationID);
            if (result.IsSuccess)
            {
                var userResult = await DataService.GetUserByName(_inviteEmail);
                if (!userResult.IsSuccess)
                {
                    ToastService.ShowToast2(userResult.Reason, Enums.ToastType.Warning);
                    return;
                }

                var user = userResult.Value;

                await UserManager.ConfirmEmailAsync(user, await UserManager.GenerateEmailConfirmationTokenAsync(user));

                _orgUsers.Add(user);

                _inviteAsAdmin = false;
                _inviteEmail = string.Empty;
                ToastService.ShowToast(L["organization.toast.accountCreated"]);
                return;
            }
            else
            {
                ToastService.ShowToast(L["organization.toast.accountCreateFailed"], classString: "bg-danger");
                return;
            }
        }
        else
        {

            var invite = new InviteViewModel()
            {
                InvitedUser = _inviteEmail,
                IsAdmin = _inviteAsAdmin
            };
            var newInvite = await DataService.AddInvite(User.OrganizationID, invite);

            if (!newInvite.IsSuccess)
            {
                ToastService.ShowToast(L["organization.toast.inviteCreateFailed", new { reason = newInvite.Reason }], classString: "bg-danger");
                return;
            }

            var inviteURL = $"{NavManager.BaseUri}Invite/{newInvite.Value.ID}";
            var emailResult = await EmailSender.SendEmailAsync(invite.InvitedUser, L["organization.inviteEmail.subject"],
                    $@"<img src='{NavManager.BaseUri}images/Remotely_Logo.png'/>
                            <br><br>
                            {L["organization.inviteEmail.body", new { url = HtmlEncoder.Default.Encode(inviteURL) }]}",
                    User.OrganizationID);
            if (emailResult)
            {
                ToastService.ShowToast(L["organization.toast.inviteSent"]);

                _inviteAsAdmin = false;
                _inviteEmail = string.Empty;
                _invites.Add(newInvite.Value);
            }
            else
            {
                ToastService.ShowToast(L["organization.toast.inviteSendFailed"], classString: "bg-danger");
            }
        }
    }

    private async Task SetUserIsAdmin(ChangeEventArgs args, RemotelyUser orgUser)
    {
        EnsureUserSet();

        if (!User.IsAdministrator)
        {
            return;
        }

        if (args.Value is not bool isAdmin)
        {
            return;
        }

        if (!CanManage(orgUser))
        {
            return;
        }

        await DataService.ChangeUserIsAdmin(User.OrganizationID, orgUser.Id, isAdmin);
        ToastService.ShowToast(L["organization.toast.adminChanged"]);
    }

    private void ShowDefaultOrgHelp()
    {
        ModalService.ShowModal(L["organization.defaultOrg.helpTitle"],
        [
            L["organization.defaultOrg.help.text"],
        ]);
    }

    private void ShowDeviceGroupHelp()
    {
        ModalService.ShowModal(L["organization.groups.title"],
        [
            L["organization.groups.help.purpose"],
            L["organization.groups.help.defaultGroup"],
            L["organization.groups.help.noGroup"],
        ]);
    }

    private void ShowInvitesHelp()
    {
        ModalService.ShowModal(L["organization.invites.title"],
        [
            L["organization.invites.help.pending"],
            L["organization.invites.help.newUser"],
            L["organization.invites.help.admin"],
        ]);
    }

    private void ShowUsersHelp()
    {
        ModalService.ShowModal(L["organization.users.title"],
        [
            L["organization.users.help.manage"],
            L["organization.users.help.admins"],
        ]);
    }
}
