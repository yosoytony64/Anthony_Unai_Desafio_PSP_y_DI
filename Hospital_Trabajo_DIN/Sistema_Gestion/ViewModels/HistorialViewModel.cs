using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using Sistema_Gestion.Data;
using Sistema_Gestion.Helpers;
using Sistema_Gestion.Models;

namespace Sistema_Gestion.ViewModels
{
    // ViewModel de la pantalla de historial clínico. Misma idea que los demás:
    // el formulario edita una COPIA del registro y solo se guarda si pasa la validación.
    public class HistorialViewModel : ViewModelBase
    {
        // Campos privados

        private readonly HistorialRepository _historialRepositorio = new();
        private readonly PacienteRepository _pacienteRepositorio = new();
        private readonly MedicoRepository _medicoRepositorio = new();
        private readonly CitaRepository _citaRepositorio = new();

        private HistorialClinico? _registroSeleccionado;
        private HistorialClinico _registroEdicion = new();
        private bool _esNuevo = true;
        private DateTime? _fechaSeleccionada = DateTime.Today;
        private string _textoBusqueda = "";

        // Propiedades enlazadas a la View

        public ObservableCollection<HistorialClinico> Registros { get; } = new();
        public ObservableCollection<Paciente> Pacientes { get; } = new();
        public ObservableCollection<Medico> Medicos { get; } = new();

        // Citas para el ComboBox. La primera (IdCita = 0) significa "sin cita asociada".
        public ObservableCollection<Cita> CitasDisponibles { get; } = new();

        // Vista de los registros con filtro (es la que usa el DataGrid).
        public ICollectionView RegistrosVista { get; }

        // Contadores de las tarjetas.
        public int TotalRegistros => Registros.Count;
        public int RegistrosConTratamiento => Registros.Count(r => !string.IsNullOrWhiteSpace(r.Tratamiento));

        // Fila elegida en el DataGrid.
        public HistorialClinico? RegistroSeleccionado
        {
            get => _registroSeleccionado;
            set
            {
                if (SetProperty(ref _registroSeleccionado, value) && value != null)
                {
                    // Cargamos una copia en el formulario. Si no tiene cita, usamos 0
                    // para que el ComboBox muestre "(Sin cita)".
                    var copia = Copiar(value);
                    copia.IdCita ??= 0;

                    RegistroEdicion = copia;
                    FechaSeleccionada = value.FechaRegistro.Date;
                    EsNuevo = false;
                    MensajeEstado = "";
                }
            }
        }

        // Registro que se edita en el formulario (copia).
        public HistorialClinico RegistroEdicion
        {
            get => _registroEdicion;
            set => SetProperty(ref _registroEdicion, value);
        }

        // El DatePicker solo da la fecha; la hora se conserva del registro.
        public DateTime? FechaSeleccionada
        {
            get => _fechaSeleccionada;
            set => SetProperty(ref _fechaSeleccionada, value);
        }

        public bool EsNuevo
        {
            get => _esNuevo;
            set
            {
                if (SetProperty(ref _esNuevo, value))
                    OnPropertyChanged(nameof(TituloFormulario));
            }
        }

        public string TituloFormulario => EsNuevo ? "Nuevo registro" : "Editar registro";

        public string TextoBusqueda
        {
            get => _textoBusqueda;
            set
            {
                if (SetProperty(ref _textoBusqueda, value))
                    RegistrosVista.Refresh();
            }
        }

        // Comandos

        public ICommand NuevoCommand { get; }
        public ICommand GuardarCommand { get; }
        public ICommand EliminarCommand { get; }
        public ICommand CancelarCommand { get; }

        // Constructor

        public HistorialViewModel()
        {
            RegistrosVista = CollectionViewSource.GetDefaultView(Registros);
            RegistrosVista.Filter = FiltrarRegistro;

            NuevoCommand = new RelayCommand(_ => Nuevo());
            GuardarCommand = new RelayCommand(_ => Guardar());
            EliminarCommand = new RelayCommand(_ => Eliminar(), _ => RegistroSeleccionado != null);
            CancelarCommand = new RelayCommand(_ => Cancelar());

            // Los datos se cargan con CargarDatos(), que llama MainViewModel al abrir la pantalla.
        }

        // Carga de datos

        // Lee de la base de datos los registros y las listas de los ComboBox.
        public void CargarDatos()
        {
            try
            {
                Pacientes.Clear();
                foreach (var p in _pacienteRepositorio.ObtenerTodos())
                    Pacientes.Add(p);

                Medicos.Clear();
                foreach (var m in _medicoRepositorio.ObtenerTodos())
                    Medicos.Add(m);

                // Primero la cita "vacía" y después todas las citas reales.
                CitasDisponibles.Clear();
                CitasDisponibles.Add(new Cita { IdCita = 0 });
                foreach (var c in _citaRepositorio.ObtenerTodas())
                    CitasDisponibles.Add(c);

                Registros.Clear();
                foreach (var r in _historialRepositorio.ObtenerTodos())
                    Registros.Add(r);

                ActualizarContadores();
            }
            catch (Exception ex)
            {
                MensajeEstado = "No se pudieron cargar los datos: " + ex.Message;
                return;
            }

            Nuevo();
        }

        private void ActualizarContadores()
        {
            OnPropertyChanged(nameof(TotalRegistros));
            OnPropertyChanged(nameof(RegistrosConTratamiento));
        }

        // Operaciones

        // Deja el formulario vacío para crear un registro.
        private void Nuevo()
        {
            RegistroSeleccionado = null;
            RegistroEdicion = new HistorialClinico { IdCita = 0 };
            FechaSeleccionada = DateTime.Today;
            EsNuevo = true;
            MensajeEstado = "";
        }

        // CREAR o ACTUALIZAR según EsNuevo, siempre validando antes.
        private void Guardar()
        {
            try
            {
                string? error = Validar();
                if (error != null)
                {
                    MensajeEstado = error;
                    return;
                }

                // Trabajamos con una copia lista para la base de datos.
                var registro = Copiar(RegistroEdicion);

                // Fecha elegida + la hora que ya tenía el registro.
                registro.FechaRegistro = FechaSeleccionada!.Value.Date + RegistroEdicion.FechaRegistro.TimeOfDay;

                // El 0 del ComboBox significa "sin cita": en la base de datos va NULL.
                if ((registro.IdCita ?? 0) == 0)
                    registro.IdCita = null;

                registro.PacienteNombre = Pacientes.FirstOrDefault(p => p.IdPaciente == registro.IdPaciente)?.NombreCompleto ?? "";
                registro.MedicoNombre = Medicos.FirstOrDefault(m => m.IdMedico == registro.IdMedico)?.NombreCompleto ?? "";

                if (EsNuevo)
                {
                    int id = _historialRepositorio.Insertar(registro);

                    var nuevo = Copiar(registro);
                    nuevo.IdHistorial = id;
                    Registros.Insert(0, nuevo);
                    RegistroSeleccionado = nuevo;
                }
                else
                {
                    _historialRepositorio.Actualizar(registro);
                    CopiarValores(registro, RegistroSeleccionado!);
                }

                RegistrosVista.Refresh();
                ActualizarContadores();
                MensajeEstado = "Registro guardado correctamente.";
            }
            catch (Exception ex)
            {
                MensajeEstado = ErroresBD.Traducir(ex);
            }
        }

        // ELIMINAR: pide confirmación y borra el registro seleccionado.
        private void Eliminar()
        {
            if (RegistroSeleccionado == null) return;

            var respuesta = MessageBox.Show(
                $"¿Eliminar el registro clínico de {RegistroSeleccionado.PacienteNombre}?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (respuesta != MessageBoxResult.Yes) return;

            try
            {
                _historialRepositorio.Eliminar(RegistroSeleccionado.IdHistorial);
                Registros.Remove(RegistroSeleccionado);
                Nuevo();
                ActualizarContadores();
                MensajeEstado = "Registro eliminado.";
            }
            catch (Exception ex)
            {
                MensajeEstado = ErroresBD.Traducir(ex);
            }
        }

        // Descarta los cambios del formulario.
        private void Cancelar()
        {
            if (RegistroSeleccionado != null)
            {
                var copia = Copiar(RegistroSeleccionado);
                copia.IdCita ??= 0;
                RegistroEdicion = copia;
                FechaSeleccionada = RegistroSeleccionado.FechaRegistro.Date;
            }
            else
            {
                Nuevo();
            }
            MensajeEstado = "";
        }

        // Validación

        // Devuelve el primer error encontrado o null si todo es correcto.
        private string? Validar()
        {
            // Claves foráneas obligatorias.
            if (RegistroEdicion.IdPaciente <= 0)
                return "Selecciona un paciente.";
            if (RegistroEdicion.IdMedico <= 0)
                return "Selecciona un médico.";

            // Fecha: no puede ser futura.
            if (FechaSeleccionada == null)
                return "Selecciona la fecha del registro.";
            if (FechaSeleccionada.Value.Date > DateTime.Today)
                return "La fecha del registro no puede ser futura.";

            // El diagnóstico es obligatorio (NOT NULL en la base de datos).
            if (string.IsNullOrWhiteSpace(RegistroEdicion.Diagnostico))
                return "El diagnóstico es obligatorio.";

            // Si se asocia una cita, tiene que ser de ese mismo paciente.
            int idCita = RegistroEdicion.IdCita ?? 0;
            if (idCita > 0)
            {
                var cita = CitasDisponibles.FirstOrDefault(c => c.IdCita == idCita);

                if (cita == null)
                    return "La cita seleccionada ya no existe.";
                if (cita.IdPaciente != RegistroEdicion.IdPaciente)
                    return "La cita seleccionada pertenece a otro paciente.";
            }

            return null;
        }

        // Buscador

        // Decide si un registro se muestra: coincide con paciente, médico, diagnóstico o tratamiento.
        private bool FiltrarRegistro(object obj)
        {
            if (obj is not HistorialClinico r) return false;
            if (string.IsNullOrWhiteSpace(TextoBusqueda)) return true;

            string texto = TextoBusqueda.Trim();
            return r.PacienteNombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || r.MedicoNombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || r.Diagnostico.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || (r.Tratamiento?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        // Utilidades

        private static HistorialClinico Copiar(HistorialClinico origen)
        {
            var copia = new HistorialClinico();
            CopiarValores(origen, copia);
            return copia;
        }

        private static void CopiarValores(HistorialClinico origen, HistorialClinico destino)
        {
            destino.IdHistorial = origen.IdHistorial;
            destino.IdPaciente = origen.IdPaciente;
            destino.IdMedico = origen.IdMedico;
            destino.IdCita = origen.IdCita;
            destino.FechaRegistro = origen.FechaRegistro;
            destino.Diagnostico = origen.Diagnostico;
            destino.Tratamiento = origen.Tratamiento;
            destino.Observaciones = origen.Observaciones;
            destino.PacienteNombre = origen.PacienteNombre;
            destino.MedicoNombre = origen.MedicoNombre;
        }
    }
}
