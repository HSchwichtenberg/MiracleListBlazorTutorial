using Blazored.Toast.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.JSInterop;
using MiracleList_Backend.Hubs;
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
 [Inject]
 IToastService toastService { get; set; } = null!;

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
  else await SendTaskListUpdate(this.Category); // andere Anwendungsinstanzen informieren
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
 public async Task NewCategoryEvent()
 {
  if (String.IsNullOrWhiteSpace(newCategoryName)) return;
  bool ok = await Execute("Anlegen der Kategorie", async () =>
  {
   var newcategory = await proxy.CreateCategoryAsync(newCategoryName, Token);
   newCategoryName = "";
   this.Task = null;
   await ShowCategorySet();
   await ShowTaskSet(newcategory);
  });
  // Andere Anwendungsinstanzen nur informieren, wenn das Anlegen geklappt hat
  if (ok) await SendCategoryListUpdate();
 }

 /// <summary>
 /// Alternative zu NewCategoryEvent: Keyup statt Keypress, da bei Keypress die Datenbindung noch nicht erfolgt ist
 /// </summary>
 public async Task NewCategory_Keyup(KeyboardEventArgs e)
 {
  if (e.Key == "Enter") await NewCategoryEvent();
 }

 /// <summary>
 /// Ereignisbehandlung: neue Aufgabe per Enter-Taste anlegen.
 /// Keyup statt Keypress, da bei Keypress die Datenbindung noch nicht erfolgt ist
 /// </summary>
 public async Task NewTask_Keyup(KeyboardEventArgs e)
 {
  if (e.Key != "Enter" || String.IsNullOrWhiteSpace(newTaskTitle) || this.Category == null) return;
  bool ok = await Execute("Anlegen der Aufgabe", async () =>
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
  // Andere Anwendungsinstanzen nur informieren, wenn das Anlegen geklappt hat
  if (ok) await SendTaskListUpdate(this.Category);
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
  else
  {
   Util.Log("Done Changed: " + t.Done);
   await SendTaskListUpdate(this.Category);
  }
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
  bool ok = await Execute("Löschen der Kategorie", async () =>
  {
   await proxy.DeleteCategoryAsync(c.CategoryID, Token);
   this.Task = null;
   this.Category = null;
   this.TaskSet = new();
   await ShowCategorySet();
   if (this.CategorySet!.Count > 0) await ShowTaskSet(CategorySet[0]);
  });
  // Andere Anwendungsinstanzen nur informieren, wenn das Löschen geklappt hat
  if (ok) await SendCategoryListUpdate();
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
  bool ok = await Execute("Löschen der Aufgabe", async () =>
  {
   await proxy.DeleteTaskAsync(taskID, Token);
   if (this.Task?.TaskID == taskID) this.Task = null;
   await ShowTaskSet(this.Category);
  });
  // Andere Anwendungsinstanzen nur informieren, wenn das Löschen geklappt hat
  if (ok) await SendTaskListUpdate(this.Category);
  // Aufruf kam aus JavaScript, nicht aus einem Blazor-Ereignis: Rendering selbst anstoßen
  await InvokeAsync(StateHasChanged);
 }

 /// <summary>
 /// Gibt die SignalR-Verbindung und die JavaScript-Objektreferenzen frei
 /// </summary>
 public async ValueTask DisposeAsync()
 {
  await DisconnectHub();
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

 #region Bidirektionale Kommunikation mit ASP.NET Core SignalR (Sprint 5)
 HubConnection? hubConnection;

 /// <summary>
 /// Lebenszyklusereignis: Verbindung zum SignalR-Hub erst im interaktiven Modus aufbauen (nicht beim Prerendering)
 /// </summary>
 protected override async Task OnAfterRenderAsync(bool firstRender)
 {
  if (firstRender) await ConnectHub();
 }

 /// <summary>
 /// Baut die Verbindung zum typisierten Hub MLHubV3 auf und registriert die Reaktionen auf eingehende Nachrichten
 /// </summary>
 async Task ConnectHub()
 {
  if (hubConnection != null || String.IsNullOrEmpty(Token)) return;
  var hubURL = new Uri(new Uri(proxy.BaseUrl), "MLHubV3");
  try
  {
   Util.Log("SignalR: Verbinde mit " + hubURL);
   var connection = new HubConnectionBuilder()
       .WithUrl(hubURL)
       .WithAutomaticReconnect()
       .Build();
   hubConnection = connection;

   // --- eingehende Nachrichten: kommen im Hintergrund an, daher per InvokeAsync() in den Kontext des Renderers wechseln
   connection.On<string>(nameof(IMLHubV3.CategoryListUpdate), (connectionID) => InvokeAsync(() => OnCategoryListUpdate(connectionID)));
   connection.On<string, BO.Category>(nameof(IMLHubV3.TaskListUpdate), (connectionID, changedCategory) => InvokeAsync(() => OnTaskListUpdate(connectionID, changedCategory)));

   // Nach automatischem Wiederverbinden gibt es eine neue Connection-ID: erneut für die Gruppe des Benutzers registrieren
   connection.Reconnected += async (connectionID) => await connection.SendAsync(nameof(IMLHubV3.Register), Token);

   // Verbindung zum SignalR-Hub starten und für Benachrichtigungen registrieren
   await connection.StartAsync();
   await connection.SendAsync(nameof(IMLHubV3.Register), Token);
   Util.Log("SignalR: Verbunden, Connection-ID " + connection.ConnectionId);
  }
  catch (Exception ex)
  {
   // Anwendung bleibt nutzbar, nur ohne Aktualisierung aus anderen Anwendungsinstanzen
   Util.Warn("SignalR: Verbindung zu " + hubURL + " nicht möglich: " + ex.Message);
   toastService.ShowWarning("Keine Verbindung zum SignalR-Hub: Änderungen in anderen Anwendungsinstanzen werden nicht automatisch angezeigt. (" + ex.Message + ")");
  }
 }

 /// <summary>
 /// Eingehende Nachricht: Kategorieliste wurde in einer anderen Anwendungsinstanz geändert
 /// </summary>
 async Task OnCategoryListUpdate(string connectionID)
 {
  if (hubConnection?.ConnectionId == connectionID) return; // eigene Änderung (zusätzliche Absicherung, MLHubV3 sendet nur an die anderen)
  toastService.ShowSuccess("Die Kategorieliste wurde in einer anderen Anwendungsinstanz geändert.");
  await Execute("Aktualisieren der Kategorien", async () =>
  {
   await ShowCategorySet();
   // Die angezeigte Kategorie wurde ggf. in der anderen Anwendungsinstanz gelöscht
   if (this.Category == null || !this.CategorySet!.Any(c => c.CategoryID == this.Category.CategoryID))
   {
    this.Task = null;
    this.Category = null;
    this.TaskSet = new();
    if (this.CategorySet!.Count > 0) await ShowTaskSet(CategorySet[0]);
   }
  });
  StateHasChanged();
 }

 /// <summary>
 /// Eingehende Nachricht: Aufgaben einer Kategorie wurden in einer anderen Anwendungsinstanz geändert
 /// </summary>
 async Task OnTaskListUpdate(string connectionID, BO.Category changedCategory)
 {
  if (hubConnection?.ConnectionId == connectionID) return; // eigene Änderung (zusätzliche Absicherung)
  string s = $"Die Aufgaben der Kategorie #{changedCategory.CategoryID} \"{changedCategory.Name}\" wurden in einer anderen Anwendungsinstanz geändert.";
  // Neu laden nur, wenn gerade die gleiche Kategorie angezeigt wird
  if (changedCategory.CategoryID != this.Category?.CategoryID)
  {
   toastService.ShowInfo(s);
   return;
  }
  toastService.ShowSuccess(s);
  await Execute("Aktualisieren der Aufgaben", async () =>
  {
   await ShowTaskSet(this.Category);
   // Die bearbeitete Aufgabe wurde ggf. in der anderen Anwendungsinstanz gelöscht
   if (this.Task != null && !this.TaskSet!.Any(t => t.TaskID == this.Task.TaskID)) this.Task = null;
  });
  StateHasChanged();
 }

 /// <summary>
 /// Informiert die anderen Anwendungsinstanzen des Benutzers, dass sich die Kategorieliste geändert hat
 /// </summary>
 Task SendCategoryListUpdate() => SendToHub(nameof(IMLHubV3.CategoryListUpdate), Token);

 /// <summary>
 /// Informiert die anderen Anwendungsinstanzen des Benutzers, dass sich die Aufgaben einer Kategorie geändert haben
 /// </summary>
 Task SendTaskListUpdate(BO.Category? c) => c == null ? System.Threading.Tasks.Task.CompletedTask : SendToHub(nameof(IMLHubV3.TaskListUpdate), Token, c);

 /// <summary>
 /// Sendet eine Nachricht an den Hub. Fehler verhindern nicht die eigentliche Datenänderung, daher nur Warnung.
 /// </summary>
 async Task SendToHub(string methodName, params object?[] args)
 {
  if (hubConnection?.State != HubConnectionState.Connected) return;
  try
  {
   await hubConnection.SendCoreAsync(methodName, args);
  }
  catch (Exception ex)
  {
   Util.Warn("SignalR: " + methodName + " nicht möglich: " + ex.Message);
   toastService.ShowWarning("Andere Anwendungsinstanzen konnten nicht über die Änderung informiert werden: " + ex.Message);
  }
 }

 /// <summary>
 /// Beendet die Verbindung zum SignalR-Hub
 /// </summary>
 async Task DisconnectHub()
 {
  if (hubConnection == null) return;
  try
  {
   await hubConnection.DisposeAsync();
  }
  catch (Exception ex)
  {
   Util.Warn("SignalR: Beenden der Verbindung fehlgeschlagen: " + ex.Message);
  }
  hubConnection = null;
 }
 #endregion
}
