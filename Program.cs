using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Fichaje;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

// Un documento por turno. Las fechas se guardan en UTC.
public class Registro
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string Empleado { get; set; } = "";
    public DateTime Entrada { get; set; }
    public DateTime? Salida { get; set; }   // null = todavía no fichó la salida
}
