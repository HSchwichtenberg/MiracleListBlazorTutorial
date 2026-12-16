using System.Threading.Tasks;

namespace MiracleList_Backend.Hubs
{
 /// <summary>
 /// Schnittstelle für MLHub. Version 3 (entspricht der Schnittstelle im MiracleList-Backend)
 /// Wird im Client verwendet, um die Namen der Hub-Methoden und Nachrichten per nameof() typsicher anzugeben.
 /// Gegenüber Version 2 überträgt TaskListUpdate nicht nur die ID der Kategorie, sondern das ganze Kategorie-Objekt, damit der Client auch den Namen auslesen kann.
 /// </summary>
 public interface IMLHubV3
 {
  Task Register(string Token);
  Task CategoryListUpdate(string Token);
  Task TaskListUpdate(string Token, BO.Category categoryID);
 }
}
