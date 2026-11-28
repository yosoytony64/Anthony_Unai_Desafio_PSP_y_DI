using Microsoft.EntityFrameworkCore;
using Sistema_Gestion.Models;

namespace Sistema_Gestion.Data
{
    // Repositorio del historial clínico. Mismo patrón que los demás repositorios.
    public class HistorialRepository
    {
        // LEER: todos los registros con el nombre del paciente y del médico.
        public List<HistorialClinico> ObtenerTodos()
        {
            using var contexto = new HospitalContext();

            var consulta = from h in contexto.Historiales.AsNoTracking()
                           join p in contexto.Pacientes on h.IdPaciente equals p.IdPaciente
                           join m in contexto.Medicos on h.IdMedico equals m.IdMedico
                           orderby h.FechaRegistro descending
                           select new
                           {
                               Registro = h,
                               PacienteNombre = p.Nombre,
                               PacienteApellidos = p.Apellidos,
                               MedicoNombre = m.Nombre,
                               MedicoApellidos = m.Apellidos
                           };

            var lista = new List<HistorialClinico>();
            foreach (var fila in consulta.ToList())
            {
                fila.Registro.PacienteNombre = fila.PacienteNombre + " " + fila.PacienteApellidos;
                fila.Registro.MedicoNombre = fila.MedicoNombre + " " + fila.MedicoApellidos;
                lista.Add(fila.Registro);
            }
            return lista;
        }

        // CREAR: inserta y devuelve el id generado por MySQL.
        public int Insertar(HistorialClinico h)
        {
            using var contexto = new HospitalContext();

            contexto.Historiales.Add(h);
            contexto.SaveChanges();

            return h.IdHistorial;
        }

        // ACTUALIZAR
        public void Actualizar(HistorialClinico h)
        {
            using var contexto = new HospitalContext();

            contexto.Historiales.Update(h);
            contexto.SaveChanges();
        }

        // ELIMINAR
        public void Eliminar(int idHistorial)
        {
            using var contexto = new HospitalContext();

            var registro = contexto.Historiales.Find(idHistorial);
            if (registro == null) return;

            contexto.Historiales.Remove(registro);
            contexto.SaveChanges();
        }

        // Para la tarjeta "Tratamientos registrados": registros que tienen un tratamiento escrito.
        public int ContarConTratamiento()
        {
            using var contexto = new HospitalContext();

            return contexto.Historiales.Count(h => h.Tratamiento != null && h.Tratamiento != "");
        }
    }
}
