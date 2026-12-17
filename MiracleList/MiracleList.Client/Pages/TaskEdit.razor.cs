using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;
using MiracleListAPI;

namespace MiracleList.Client.Pages;

/// <summary>
/// Bearbeitungsformular für eine Aufgabe
/// </summary>
public partial class TaskEdit(AuthenticationStateProvider am, MiracleListProxy proxy, IJSRuntime js)
{
 /// <summary>
 /// Zu bearbeitende Aufgabe
 /// </summary>
 [Parameter]
 [EditorRequired]
 public BO.Task? Task { get; set; }

 /// <summary>
 /// Ereignis, wenn die Bearbeitung beendet ist. True = gespeichert, False = Cancel
 /// </summary>
 [Parameter]
 public EventCallback<bool> OnTaskChanged { get; set; }

 /// <summary>
 /// Ereignis, wenn ein Feld verlassen wurde: Die aufrufende Komponente soll sich neu rendern
 /// </summary>
 [Parameter]
 public EventCallback OnUIUpdate { get; set; }

 public string ErrorMessage { get; set; } = "";
 public bool IsBusy { get; set; }

 // true, sobald die Maustaste auf "Cancel" gedrückt wurde
 bool cancelPending = false;
 // true, wenn die Bearbeitung regulär beendet wird (dann keine Rückfrage beim Navigieren)
 bool closing = false;
 int? currentTaskID;

 /// <summary>
 /// Lebenszyklusereignis: Zustand zurücksetzen, wenn eine andere Aufgabe übergeben wird
 /// </summary>
 protected override void OnParametersSet()
 {
  if (Task?.TaskID != currentTaskID)
  {
   currentTaskID = Task?.TaskID;
   cancelPending = false;
   closing = false;
   ErrorMessage = "";
  }
 }

 /// <summary>
 /// Wird nach dem Verlassen eines Feldes aufgerufen und aktualisiert die Aufgabenliste in der aufrufenden Komponente
 /// </summary>
 async Task UIUpdate()
 {
  if (cancelPending) return; // Benutzer bricht gerade ab: geänderten Wert nicht mehr in der Liste zeigen
  await OnUIUpdate.InvokeAsync();
 }

 /// <summary>
 /// Speichert die Änderungen im Backend
 /// </summary>
 protected async Task Save()
 {
  if (Task == null) return;
  IsBusy = true;
  ErrorMessage = "";
  try
  {
   await proxy.ChangeTaskAsync(this.Task, (am as AuthenticationManager)?.Token);
   closing = true;
   await OnTaskChanged.InvokeAsync(true);
  }
  catch (Exception ex)
  {
   ErrorMessage = "Speichern nicht möglich: " + ex.Message;
  }
  finally
  {
   IsBusy = false;
  }
 }

 /// <summary>
 /// Verwirft die Änderungen (die aufrufende Komponente lädt die Aufgaben neu)
 /// </summary>
 protected async Task Cancel()
 {
  closing = true;
  cancelPending = false;
  await OnTaskChanged.InvokeAsync(false);
 }

 /// <summary>
 /// Rückfrage vor einer Navigation innerhalb der Anwendung, solange das Formular geöffnet ist
 /// </summary>
 async Task OnBeforeInternalNavigation(LocationChangingContext context)
 {
  if (closing || Task == null) return;
  bool leave;
  try
  {
   leave = await js.InvokeAsync<bool>("confirm", "Die Aufgabe ist noch in Bearbeitung. Seite trotzdem verlassen? Nicht gespeicherte Änderungen gehen verloren.");
  }
  catch (JSException)
  {
   leave = true; // ohne Rückfragemöglichkeit Navigation nicht blockieren
  }
  if (!leave) context.PreventNavigation();
 }
}