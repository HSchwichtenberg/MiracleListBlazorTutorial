using Microsoft.AspNetCore.Components;
using MiracleListAPI;

namespace MiracleList.Client.Pages;

public partial class Home(AuthenticationManager am, MiracleListProxy proxy, NavigationManager nav)
{
 //[Inject]
 //AuthenticationManager am { get; set; }
 //[Inject]
 //MiracleListProxy proxy { get; set; }

 bool IsActiveCategory(BO.Category c)
 {
  return Category != null && c.CategoryID == Category.CategoryID;
 }

 string? GetCategoryColor(BO.Category c)
 {
  return IsActiveCategory(c) ? "#E0EEFA" : null;
 }

 protected override void OnInitialized()
 {
  Util.Log(nameof(Home));
 }

 // Startwert null: nur dann werden die Daten geladen (nicht schon aus dem Prerendering vorhanden)
 [PersistentState] // NEU in .NET 10.0
 public List<BO.Category>? CategorySet { get; set; }

 [PersistentState] // NEU in .NET 10.0
 public List<BO.Task>? TaskSet { get; set; }

 [PersistentState]
 public BO.Category? Category { get; set; }

 [PersistentState]
 public BO.Task? Task { get; set; }

 public string ErrorMessage { get; set; } = "";

 /// <summary>
 /// Lebenszyklusereignis: Anmeldung und Laden der Daten, wenn sie nicht schon aus dem Prerendering vorliegen
 /// </summary>
 protected override async Task OnInitializedAsync()
 {
  // TODO: Muss später im Anmeldebildschirm erfolgen
  // Anmeldung auch dann, wenn die Daten schon aus dem Prerendering vorliegen: Der interaktive Modus hat eine eigene Instanz des AuthenticationManager (Token für spätere Klicks)
  bool loginOK;
  try
  {
   loginOK = await am.Login();
  }
  catch (Exception ex)
  {
   // z.B. fehlende Client-ID im AuthenticationManager
   ErrorMessage = "Anmeldung nicht möglich: " + ex.Message;
   return;
  }
  await Util.Log("Login", loginOK);
  if (!loginOK)
  {
   ErrorMessage = "Anmeldung nicht möglich: Client-ID, Benutzername und Kennwort im AuthenticationManager prüfen (Details in der Browserkonsole).";
   return;
  }

  if (CategorySet != null) return; // Daten liegen schon aus dem Prerendering vor

  try
  {
   CategorySet = await proxy.CategorySetAsync(am.Token);
   if (CategorySet.Any()) await ShowTaskSet(CategorySet.First());
   else TaskSet = new();
   await Util.Log("Category Count", CategorySet.Count);
  }
  catch (Exception ex)
  {
   ErrorMessage = "Laden der Daten nicht möglich: " + ex.Message;
   Util.Warn(ErrorMessage);
  }
 }

 /// <summary>
 /// Lädt die Aufgaben der übergebenen Kategorie
 /// </summary>
 async Task ShowTaskSet(BO.Category c)
 {
  this.Category = c;
  this.Task = null;
  try
  {
   ErrorMessage = "";
   this.TaskSet = await proxy.TaskSetAsync(c.CategoryID, am.Token);
  }
  catch (Exception ex)
  {
   ErrorMessage = "Laden der Aufgaben nicht möglich: " + ex.Message;
   Util.Warn(ErrorMessage);
  }
 }

 void ShowTaskDetails(BO.Task t)
 {
  this.Task = t;
 }
}
