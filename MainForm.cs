using System.Globalization;
using MongoDB.Driver;

namespace Fichaje;

public class MainForm : Form
{
    // Cambiá esta cadena si tu MongoDB está en otro servidor (o usás Atlas).
    private const string Conexion = "mongodb://localhost:27017/?serverSelectionTimeoutMS=5000";

    private readonly IMongoCollection<Registro> _registros =
        new MongoClient(Conexion).GetDatabase("fichaje").GetCollection<Registro>("registros");

    private readonly CultureInfo _es = new("es-AR");
    private readonly TextBox _txtNombre = new() { Width = 180, PlaceholderText = "Nombre o legajo" };
    private readonly DateTimePicker _dtpSemana = new() { Width = 110, Format = DateTimePickerFormat.Short };
    private readonly Button _btnEntrada = new() { Text = "Fichar entrada", AutoSize = true };
    private readonly Button _btnSalida = new() { Text = "Fichar salida", AutoSize = true };
    private readonly Button _btnVer = new() { Text = "Ver horas", AutoSize = true };
    private readonly DataGridView _grilla = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };
    private readonly Label _lblTotal = new()
    {
        Dock = DockStyle.Bottom,
        Height = 40,
        TextAlign = ContentAlignment.MiddleRight,
        Font = new Font("Segoe UI", 12, FontStyle.Bold)
    };

    public MainForm()
    {
        Text = "Fichaje";
        ClientSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterScreen;

        _grilla.Columns.Add("dia", "Día");
        _grilla.Columns.Add("entrada", "Entrada");
        _grilla.Columns.Add("salida", "Salida");
        _grilla.Columns.Add("horas", "Horas");

        var barra = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        barra.Controls.AddRange(new Control[] { _txtNombre, _btnEntrada, _btnSalida, _dtpSemana, _btnVer });

        Controls.Add(_grilla);
        Controls.Add(barra);
        Controls.Add(_lblTotal);
        AcceptButton = _btnVer;   // Enter = ver horas

        _btnEntrada.Click += async (_, _) => await Ejecutar(FicharEntrada);
        _btnSalida.Click += async (_, _) => await Ejecutar(FicharSalida);
        _btnVer.Click += async (_, _) => await Ejecutar(CargarSemana);
        _txtNombre.TextChanged += (_, _) => { _grilla.Rows.Clear(); _lblTotal.Text = ""; };
    }

    private string Empleado => _txtNombre.Text.Trim().ToLower();

    // Valida el nombre, evita el doble clic y muestra los errores.
    private async Task Ejecutar(Func<Task> accion)
    {
        if (Empleado == "")
        {
            MessageBox.Show("Escribí tu nombre o legajo.");
            return;
        }

        _btnEntrada.Enabled = _btnSalida.Enabled = _btnVer.Enabled = _txtNombre.Enabled = false;
        try
        {
            await accion();
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo acceder a la base de datos. Revisá que MongoDB esté iniciado.\n\n" + ex.Message);
        }
        finally
        {
            _btnEntrada.Enabled = _btnSalida.Enabled = _btnVer.Enabled = _txtNombre.Enabled = true;
        }
    }

    private async Task<Registro?> TurnoAbierto()
    {
        string emp = Empleado;
        return await _registros.Find(r => r.Empleado == emp && r.Salida == null).FirstOrDefaultAsync();
    }

    private async Task FicharEntrada()
    {
        var abierto = await TurnoAbierto();
        if (abierto != null)
        {
            MessageBox.Show($"Ya fichaste la entrada el {abierto.Entrada.ToLocalTime():dd/MM HH:mm}. Falta la salida.");
            return;
        }

        await _registros.InsertOneAsync(new Registro { Empleado = Empleado, Entrada = DateTime.UtcNow });
        _dtpSemana.Value = DateTime.Now;
        await CargarSemana();
        MessageBox.Show($"Entrada registrada a las {DateTime.Now:HH:mm}.");
    }

    private async Task FicharSalida()
    {
        var abierto = await TurnoAbierto();
        if (abierto == null)
        {
            MessageBox.Show("No tenés una entrada abierta. Primero fichá la entrada.");
            return;
        }

        var ahora = DateTime.UtcNow;
        await _registros.UpdateOneAsync(
            r => r.Id == abierto.Id,
            Builders<Registro>.Update.Set(r => r.Salida, ahora));

        _dtpSemana.Value = abierto.Entrada.ToLocalTime();   // muestra la semana de ese turno
        await CargarSemana();
        MessageBox.Show($"Salida registrada. Trabajaste {Formato(ahora - abierto.Entrada)}.");
    }

    // La semana va de lunes a domingo. Un turno cuenta en la semana de su entrada.
    private async Task CargarSemana()
    {
        DateTime dia = _dtpSemana.Value.Date;
        DateTime lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
        DateTime desde = lunes.ToUniversalTime();
        DateTime hasta = lunes.AddDays(7).ToUniversalTime();
        string emp = Empleado;

        var lista = await _registros
            .Find(r => r.Empleado == emp && r.Entrada >= desde && r.Entrada < hasta)
            .SortBy(r => r.Entrada)
            .ToListAsync();

        _grilla.Rows.Clear();
        TimeSpan total = TimeSpan.Zero;

        foreach (var r in lista)
        {
            DateTime entrada = r.Entrada.ToLocalTime();
            string salida = "-", horas = "En curso";

            if (r.Salida is DateTime s)
            {
                TimeSpan duracion = s - r.Entrada;
                total += duracion;
                salida = s.ToLocalTime().ToString("HH:mm");
                horas = Formato(duracion);
            }

            _grilla.Rows.Add(entrada.ToString("dddd dd/MM", _es), entrada.ToString("HH:mm"), salida, horas);
        }

        _lblTotal.Text = $"Total semana del {lunes:dd/MM}: {Formato(total)}";
    }

    private static string Formato(TimeSpan t) => $"{(int)t.TotalHours} h {t.Minutes:00} min";
}
