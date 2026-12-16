using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;

namespace MiracleList.Client.Pages;

/// <summary>
/// Anmeldeseite (Routen / und /Login) und Abmeldung (Route /Logout)
/// </summary>
public partial class Login(AuthenticationStateProvider asp, NavigationManager nav)
{
 public string Username { get; set; } = "";
 public string Password { get; set; } = "";
 public string Message { get; set; } = "";
 public bool IsBusy { get; set; }

 [CascadingParameter]
 Task<AuthenticationState>? authenticationStateTask { get; set; }

 AuthenticationManager am => (AuthenticationManager)asp;

 /// <summary>
 /// Lebenszyklusereignis: Abmeldung bei Aufruf von /Logout
 /// </summary>
 protected override async Task OnParametersSetAsync()
 {
  // Beim Prerendering gibt es eine eigene Instanz des AuthenticationManager: erst im interaktiven Modus abmelden
  if (!RendererInfo.IsInteractive) return;

  if (nav.Uri.Contains("/logout", StringComparison.OrdinalIgnoreCase))
  {
   if (am.Token != null) await am.Logout();
   Message = "Sie wurden abgemeldet.";
   nav.NavigateTo("/Login", replace: true);
  }
 }

 /// <summary>
 /// Anmeldung per Enter-Taste im Kennwortfeld
 /// </summary>
 async Task Password_Keyup(KeyboardEventArgs e)
 {
  if (e.Key == "Enter") await StartLogin();
 }

 /// <summary>
 /// Anmeldung beim Backend und Weiterleitung auf /Main
 /// </summary>
 async Task StartLogin()
 {
  if (String.IsNullOrWhiteSpace(Username) || String.IsNullOrEmpty(Password))
  {
   Message = "Bitte Benutzername und Kennwort eingeben!";
   return;
  }
  IsBusy = true;
  Message = "";
  try
  {
   if (await am.Login(Username, Password)) nav.NavigateTo("/Main");
   else Message = "Anmeldung fehlgeschlagen: Benutzername oder Kennwort falsch oder Backend nicht erreichbar.";
  }
  catch (Exception ex)
  {
   // z.B. fehlende Client-ID im AuthenticationManager
   Message = "Anmeldung nicht möglich: " + ex.Message;
  }
  finally
  {
   IsBusy = false;
  }
 }
}
