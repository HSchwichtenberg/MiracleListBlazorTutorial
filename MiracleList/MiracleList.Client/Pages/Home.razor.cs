using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MiracleListAPI;

namespace MiracleList.Client.Pages;

/// <summary>
/// Hauptseite mit Kategorien, Aufgaben und Bearbeitungsformular
/// </summary>
public partial class Home : IAsyncDisposable
{
 [Inject]
 public AuthenticationStateProvider am { get; set; } = null!;
 [Inject]
 public MiracleListProxy proxy { get; set; } = null!;
 [Inject]
 IJSRuntime js { get; set; } = null!;

 string? Token => (am as AuthenticationManager)?.Token;

 #region Properties zur Datenbindung
 // [PersistentState]: Daten aus dem Prerendering werden in den interaktiven Modus übernommen (kein doppeltes Laden, kein Flackern)
 [PersistentState]
 public List<BO.Category>? CategorySet { get; set; }
 [PersistentState]
 public List<BO.Task>? TaskSet { get; set; }
 [PersistentState]
 public BO.Category? Category { get; set; }
 public BO.Task? Task { get; set; }
 public string ErrorMessage { get; set; } = "";

 string newCategoryName { get; set; } = "";
 string newTaskTitle { get; set; } = "";
 #endregion

 // Für JavaScript-Isolation und Rückruf aus JavaScript
 IJSObjectReference? jsUtil;
 DotNetObjectReference<Home>? dotnetObj;

 /// <summary>
 /// Lebenszyklusereignis: Daten nur laden, wenn sie nicht schon aus dem Prerendering vorliegen
 /// </summary>
 protected override async Task OnInitializedAsync()
 {
  Util.Log(nameof(Home));
  if (this.CategorySet == null || this.TaskSet == null)
  {
   await LoadData();
  }
 }

 /// <summary>
 /// Lädt die Kategorien und die Aufgaben der ersten Kategorie
 /// </summary>
 async Task LoadData()
 {
  if (String.IsNullOrEmpty(Token)) return; // ohne Anmeldung kein Zugriff auf das Backend
  await Execute("Laden der Daten", async () =>
  {
   await ShowCategorySet();
   if (this.CategorySet!.Count > 0) await ShowTaskSet(CategorySet[0]);
   else { this.Category = null; this.TaskSet = new(); }
   await Util.Log("Category Count", CategorySet.Count);
  });
 }

 /// <summary>
 /// Führt einen Backend-Zugriff aus und zeigt im Fehlerfall eine Meldung an
 /// </summary>
 /// <returns>true, wenn kein Fehler aufgetreten ist</returns>
 async Task<bool> Execute(string action, Func<Task> operation)
 {
  try
  {
   ErrorMessage = "";
   await operation();
   return true;
  }
  catch (Exception ex)
  {
   ErrorMessage = $"{action} nicht möglich: {ex.Message}";
   await Util.Error(ErrorMessage);
   await Util.Alert(ErrorMessage);
   return false;
  }
 }

 async Task ShowCategorySet()
 {
  this.CategorySet = await proxy.CategorySetAsync(Token);
 }

 async Task ShowTaskSet(BO.Category? c)
 {
  if (c == null) return;
  this.Category = c;
  this.TaskSet = await proxy.TaskSetAsync(c.CategoryID, Token);
 }

 /// <summary>
 /// Ereignisbehandlung: Benutzer wählt eine Kategorie
 /// </summary>
 async Task SelectCategory(BO.Category c)
 {
  this.Task = null;
  await Execute("Laden der Aufgaben", () => ShowTaskSet(c));
 }

 bool IsActiveCategory(BO.Category c)
 {
  return Category != null && c.CategoryID == Category.CategoryID;
 }

 void ShowTaskDetails(BO.Task t)
 {
  this.Task = t;
 }

 #region Zusammenspiel mit TaskEdit
 public bool UIShouldRender { get; set; } = true;

 /// <summary>
 /// Ereignis aus TaskEdit: Bearbeitung beendet (true = gespeichert, false = Cancel)
 /// </summary>
 public async Task OnTaskChanged(bool saved)
 {
  // Rendering unterdrücken, damit bei Cancel nicht kurz der geänderte Wert erscheint
  this.UIShouldRender = false;
  if (!saved) // Neuladen, um zum alten Zustand des Task-Objekts zu kommen
  {
   await Execute("Laden der Aufgaben", () => ShowTaskSet(this.Category));
  }
  this.Task = null;
  this.UIShouldRender = true;
 }

 /// <summary>
 /// Ereignis aus TaskEdit: Feld wurde verlassen, Aufgabenliste soll den geänderten Wert sofort zeigen.
 /// Der Aufruf eines EventCallback löst das Rendering dieser Komponente aus.
 /// </summary>
 void TaskUIUpdate()
 {
 }

 protected override bool ShouldRender()
 {
  return this.UIShouldRender;
 }
 #endregion

 #region Neue Kategorien und Aufgaben
 /// <summary>
 /// Ereignisbehandlung: neue Kategorie anlegen (per @bind:after)
 /// </summary>
 public async Task NewCatEvent()
 {
  if (String.IsNullOrWhiteSpace(newCategoryName)) return;
  await Execute("Anlegen der Kategorie", async () =>
  {
   var newcategory = await proxy.CreateCategoryAsync(newCategoryName, Token);
   newCategoryName = "";
   this.Task = null;
   await ShowCategorySet();
   await ShowTaskSet(newcategory);
  });
 }

 /// <summary>
 /// Alternative zu NewCatEvent: Keyup statt Keypress, da bei Keypress die Datenbindung noch nicht erfolgt ist
 /// </summary>
 public async Task NewCategory_Keyup(KeyboardEventArgs e)
 {
  if (e.Key == "Enter") await NewCatEvent();
 }

 /// <summary>
 /// Ereignisbehandlung: neue Aufgabe per Enter-Taste anlegen.
 /// Keyup statt Keypress, da bei Keypress die Datenbindung noch nicht erfolgt ist
 /// </summary>
 public async Task NewTask_Keyup(KeyboardEventArgs e)
 {
  if (e.Key != "Enter" || String.IsNullOrWhiteSpace(newTaskTitle) || this.Category == null) return;
  await Execute("Anlegen der Aufgabe", async () =>
  {
   var t = new BO.Task();
   t.TaskID = 0; // notwendig für Server, da der die ID vergibt
   t.Title = newTaskTitle;
   t.CategoryID = this.Category.CategoryID;
   t.Importance = BO.Importance.B;
   t.Created = DateTime.Now;
   t.Due = null;
   t.Order = 0;
   t.Note = "";
   t.Done = false;
   await proxy.CreateTaskAsync(t, Token);
   await ShowTaskSet(this.Category);
   this.newTaskTitle = "";
  });
 }

 /// <summary>
 /// Ereignisbehandlung: Checkbox "erledigt" wurde geändert
 /// </summary>
 async Task ChangeTaskDone(BO.Task t)
 {
  if (!await Execute("Ändern des Status", () => proxy.ChangeTaskDoneAsync(t.TaskID, t.Done, Token)))
  {
   t.Done = !t.Done; // Anzeige zurücksetzen, da nicht gespeichert
  }
  else Util.Log("Done Changed: " + t.Done);
 }
 #endregion

 #region Löschen mit JavaScript-Interoperabilität
 /// <summary>
 /// Lädt JSUtil.js erst bei Bedarf (JavaScript-Isolation)
 /// </summary>
 async Task<IJSObjectReference> GetJSUtil()
 {
  jsUtil ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/JSUtil.js");
  return jsUtil;
 }

 /// <summary>
 /// Ereignisbehandlung: Benutzer löscht Kategorie (Rückfrage über eigene JavaScript-Funktion als Wrapper um confirm())
 /// </summary>
 /// <param name="c">zu löschende Kategorie</param>
 public async Task RemoveCategory(BO.Category c)
 {
  try
  {
   var module = await GetJSUtil();
   if (!await module.InvokeAsync<bool>("confirmWithLog", "Remove Category #" + c.CategoryID + ": " + c.Name + "?", true)) return;
  }
  catch (JSException ex)
  {
   ErrorMessage = "Rückfrage nicht möglich: " + ex.Message;
   return;
  }
  await Execute("Löschen der Kategorie", async () =>
  {
   await proxy.DeleteCategoryAsync(c.CategoryID, Token);
   this.Task = null;
   this.Category = null;
   this.TaskSet = new();
   await ShowCategorySet();
   if (this.CategorySet!.Count > 0) await ShowTaskSet(CategorySet[0]);
  });
 }

 /// <summary>
 /// Ereignisbehandlung: Benutzer löscht Aufgabe (Rückfrage über modalen Bootstrap-Dialog, Antwort kommt asynchron über ConfirmRemoveTask())
 /// </summary>
 public async Task RemoveTask(BO.Task t)
 {
  try
  {
   var module = await GetJSUtil();
   dotnetObj ??= DotNetObjectReference.Create(this);
   await module.InvokeVoidAsync("showConfirmModal", dotnetObj, nameof(ConfirmRemoveTask), "Remove Task #" + t.TaskID + ": " + t.Title + "?", t.TaskID);
  }
  catch (JSException ex)
  {
   ErrorMessage = "Rückfrage nicht möglich: " + ex.Message;
  }
 }

 /// <summary>
 /// Rückruf aus JavaScript nach Schließen des modalen Dialogs
 /// </summary>
 /// <param name="confirmed">true, wenn der Benutzer "Ja" gewählt hat</param>
 /// <param name="taskID">ID der zu löschenden Aufgabe</param>
 [JSInvokable]
 public async Task ConfirmRemoveTask(bool confirmed, int taskID)
 {
  if (!confirmed) return;
  await Execute("Löschen der Aufgabe", async () =>
  {
   await proxy.DeleteTaskAsync(taskID, Token);
   if (this.Task?.TaskID == taskID) this.Task = null;
   await ShowTaskSet(this.Category);
  });
  // Aufruf kam aus JavaScript, nicht aus einem Blazor-Ereignis: Rendering selbst anstoßen
  await InvokeAsync(StateHasChanged);
 }

 /// <summary>
 /// Gibt die JavaScript-Objektreferenzen frei
 /// </summary>
 public async ValueTask DisposeAsync()
 {
  dotnetObj?.Dispose();
  if (jsUtil != null)
  {
   try
   {
    await jsUtil.DisposeAsync();
   }
   catch (JSDisconnectedException)
   {
    // Verbindung zum Browser besteht nicht mehr (Blazor Server): nichts zu tun
   }
  }
 }
 #endregion
}