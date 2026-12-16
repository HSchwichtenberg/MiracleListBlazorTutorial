using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MiracleListAPI;

namespace MiracleList.Client.Pages;

/// <summary>
/// Hauptseite mit Kategorien, Aufgaben und Bearbeitungsformular
/// </summary>
public partial class Home
{
 [Inject]
 public AuthenticationManager am { get; set; } = null!;
 [Inject]
 public MiracleListProxy proxy { get; set; } = null!;
 [Inject]
 IJSRuntime js { get; set; } = null!;

 string? Token => am.Token;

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
 /// Meldet den Benutzer an (TODO: muss später im Anmeldebildschirm erfolgen) und lädt die Kategorien und die Aufgaben der ersten Kategorie
 /// </summary>
 async Task LoadData()
 {
  if (String.IsNullOrEmpty(Token) && !await am.Login())
  {
   ErrorMessage = "Anmeldung nicht möglich: Client-ID, Benutzername und Kennwort im AuthenticationManager prüfen (Details in der Browserkonsole).";
   return;
  }
  await Execute("Laden der Daten", async () =>
  {
   await ShowCategorySet();
   if (this.CategorySet!.Count > 0) await ShowTaskSet(CategorySet[0]);
   else { this.Category = null; this.TaskSet = new(); }
   Util.Log("Category Count", CategorySet.Count);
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
   Util.Warn(ErrorMessage);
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
 public async Task TaskHasChanged(bool saved)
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
 /// Ereignisbehandlung: Benutzer löscht Kategorie (Rückfrage per JavaScript-Funktion confirm())
 /// </summary>
 /// <param name="c">zu löschende Kategorie</param>
 public async Task RemoveCategory(BO.Category c)
 {
  if (!await Confirm("Remove Category #" + c.CategoryID + ": " + c.Name + "?")) return;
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
 /// Ereignisbehandlung: Benutzer löscht Aufgabe (Rückfrage per JavaScript-Funktion confirm())
 /// </summary>
 /// <param name="t">zu löschende Aufgabe</param>
 public async Task RemoveTask(BO.Task t)
 {
  if (!await Confirm("Remove Task #" + t.TaskID + ": " + t.Title + "?")) return;
  await Execute("Löschen der Aufgabe", async () =>
  {
   await proxy.DeleteTaskAsync(t.TaskID, Token);
   if (this.Task?.TaskID == t.TaskID) this.Task = null;
   await ShowTaskSet(this.Category);
  });
 }

 /// <summary>
 /// Modale Rückfrage über die JavaScript-Funktion confirm() des Browsers
 /// </summary>
 /// <returns>true, wenn der Benutzer bestätigt hat</returns>
 async Task<bool> Confirm(string text)
 {
  try
  {
   return await js.InvokeAsync<bool>("confirm", text);
  }
  catch (JSException ex)
  {
   ErrorMessage = "Rückfrage nicht möglich: " + ex.Message;
   return false;
  }
 }
 #endregion
}
