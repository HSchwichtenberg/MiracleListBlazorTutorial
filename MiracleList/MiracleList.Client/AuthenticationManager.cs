using System.Security.Claims;
using ITVisions.Blazor;
using Microsoft.AspNetCore.Components.Authorization;
using MiracleListAPI;

namespace MiracleList.Client;

// Primärkonstruktorparameter werden per DI befüllt!!!
public class AuthenticationManager(MiracleListProxy proxy, BlazorUtil util) : AuthenticationStateProvider
{
 private const string IHRE_CLIENT_ID = "TODO"; // https://miraclelistbackend.azurewebsites.net/clientid

 public LoginInfo? CurrentLoginInfo { get; set; } = null;
 public string? Token => CurrentLoginInfo?.Token;

 public async Task<bool> Login(string username, string password)
 {
  var loginInfo = new LoginInfo();
  loginInfo.ClientID = IHRE_CLIENT_ID;
  loginInfo.Username = username;
  loginInfo.Password = password;
  return await LoginInternal(loginInfo);
 }

 /// <summary>
 /// Nur für Debugging
 /// </summary>
 /// <returns></returns>
 public async Task<bool> Login()
 {
  var loginInfo = new LoginInfo();
  loginInfo.ClientID = IHRE_CLIENT_ID;
  loginInfo.Username = "Maxi@Mustermann.de";
  loginInfo.Password = "geheim";
  return await LoginInternal(loginInfo);
 }

 /// <summary>
 /// Meldet den Benutzer im Backend (/Logoff) ab, sodass GetAuthenticationStateAsync() keinen Benutzer mehr liefert
 /// </summary>
 public async Task Logout()
 {
  util.Log("Logout");
  var token = this.Token;
  CurrentLoginInfo = null;
  if (!String.IsNullOrEmpty(token))
  {
   try
   {
    await proxy.LogoffAsync(token);
   }
   catch (Exception ex)
   {
    // Abmeldung lokal trotzdem durchführen, auch wenn das Backend nicht erreichbar ist
    util.Warn("Abmeldung im Backend nicht möglich: " + ex.Message);
   }
  }
  Notify();
 }

 private async Task<bool> LoginInternal(LoginInfo loginInfo)
 {
  if (loginInfo.ClientID == "TODO")
  {
   throw new ApplicationException("Sie müssen im AuthenticationManager Ihre Client-ID eintragen, siehe http://miraclelistbackend.azurewebsites.net/!");
  }

  try
  {
   CurrentLoginInfo = await proxy.LoginAsync(loginInfo);

   if (CurrentLoginInfo != null && !String.IsNullOrEmpty(CurrentLoginInfo.Token)
    )
   {
    // erfolgreich
    util.Log("Anmeldung ok. Token = " + CurrentLoginInfo.Token);
    Notify();
    return true;
   }
   else
   {
    // nicht erfolgreich
    util.Warn("Anmeldung nicht ok " + CurrentLoginInfo?.Message);
    this.CurrentLoginInfo = null;
    Notify();
    return false;
   }
  }
  catch (Exception ex)
  {
   util.Warn("Anmeldung nicht möglich " + ex.Message);
   this.CurrentLoginInfo = null;
   Notify();
   return false;
  }
 }

 private void Notify()
 {
  util.Log("Notify: " + CurrentLoginInfo?.Username);
  this.NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
 }

 public override Task<AuthenticationState> GetAuthenticationStateAsync()
 {
  if (this.CurrentLoginInfo != null && !String.IsNullOrEmpty(this.CurrentLoginInfo.Token) && !String.IsNullOrEmpty(proxy.BaseUrl))
  {
   const string authType = "MiracleList WebAPI Authentication";
   var identity = new ClaimsIdentity(new[]
   {
    new Claim("Backend", proxy.BaseUrl),
    new Claim("ClaimTypes.Sid", this.CurrentLoginInfo.Token), // use SID claim for token
    new Claim(ClaimTypes.Name, this.CurrentLoginInfo.Username),
    }, authType);

   var cp = new ClaimsPrincipal(identity);
   var state = new AuthenticationState(cp);
   util.Log("GetAuthenticationStateAsync: " + this.CurrentLoginInfo.Username);
   return Task.FromResult(state);
  }
  else
  {
   util.Log("GetAuthenticationStateAsync: no user");
   var state = new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
   return Task.FromResult(state);
  }
 }
}