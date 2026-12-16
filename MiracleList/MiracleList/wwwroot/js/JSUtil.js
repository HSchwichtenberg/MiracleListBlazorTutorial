// JavaScript-Hilfsfunktionen für MiracleList.
// Die Datei wird per JavaScript-Isolation erst bei Bedarf geladen: js.InvokeAsync<IJSObjectReference>("import", "./js/JSUtil.js")

/**
 * Wrapper um confirm() mit optionaler Ausgabe in die Browserkonsole
 * @param {string} text Frage an den Benutzer
 * @param {boolean} log true = Ausgabe vor und nach der Frage in die Browserkonsole
 * @returns {boolean} Antwort des Benutzers
 */
export function confirmWithLog(text, log) {
 if (log) console.log("JSUtil.confirmWithLog: Frage an Benutzer: " + text);
 const result = confirm(text);
 if (log) console.log("JSUtil.confirmWithLog: Antwort: " + result);
 return result;
}

/**
 * Zeigt den modalen Bootstrap-Dialog #confirmModal. Anders als confirm() läuft modal() asynchron,
 * daher wird die Antwort per Rückruf an eine mit [JSInvokable] annotierte .NET-Methode gemeldet.
 * @param {object} dotnetObj DotNetObjectReference der aufrufenden Komponente
 * @param {string} methodName Name der .NET-Methode (Parameter: bool confirmed, int id)
 * @param {string} text Frage an den Benutzer
 * @param {number} id ID des betroffenen Objekts
 */
export function showConfirmModal(dotnetObj, methodName, text, id) {
 const $ = window.jQuery;
 $("#confirmModal-text").text(text);
 // Alte Ereignisbindungen entfernen, sonst würden frühere Rückrufe mehrfach ausgelöst
 $("#confirmModal-btn-yes").off().on("click", function () {
  $("#confirmModal").modal("hide");
  dotnetObj.invokeMethodAsync(methodName, true, id);
 });
 $("#confirmModal-btn-no").off().on("click", function () {
  $("#confirmModal").modal("hide");
  dotnetObj.invokeMethodAsync(methodName, false, id);
 });
 $("#confirmModal").modal("show");
}
