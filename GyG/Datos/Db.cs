using System.Data;
using Dapper;
using Npgsql;

namespace GyG.Datos;

/// <summary>Acceso a datos: todas las consultas pasan por aquí y siempre con parámetros.</summary>
public static class Db
{
    static Db() => DefaultTypeMap.MatchNamesWithUnderscores = true;

    public static List<T> Lista<T>(string sql, object? p = null)
    {
        using var c = Conexion.ObtenerConexion();
        return c.Query<T>(sql, p).AsList();
    }

    public static T? Uno<T>(string sql, object? p = null)
    {
        using var c = Conexion.ObtenerConexion();
        return c.QueryFirstOrDefault<T>(sql, p);
    }

    public static T Escalar<T>(string sql, object? p = null)
    {
        using var c = Conexion.ObtenerConexion();
        return c.ExecuteScalar<T>(sql, p)!;
    }

    public static DataTable Tabla(string sql, object? p = null)
    {
        using var c = Conexion.ObtenerConexion();
        using var r = c.ExecuteReader(sql, p);
        // Se copia a mano: DataTable.Load deduce restricciones (únicos, no nulos) que no aplican a consultas con JOIN.
        var t = new DataTable();
        for (var i = 0; i < r.FieldCount; i++) t.Columns.Add(r.GetName(i), r.GetFieldType(i));
        var fila = new object[r.FieldCount];
        while (r.Read())
        {
            r.GetValues(fila);
            t.Rows.Add(fila);
        }
        return t;
    }

    public static int Ejecutar(string sql, object? p = null)
    {
        using var c = Conexion.ObtenerConexion();
        return c.Execute(sql, p);
    }

    /// <summary>Para UPDATE/DELETE de un registro: la seguridad por filas filtra en silencio, así que 0 filas es un error.</summary>
    public static void EjecutarUno(string sql, object p)
    {
        if (Ejecutar(sql, p) != 1)
            throw new InvalidOperationException("No se guardó el cambio: el registro ya no existe, está cerrado o no tiene permiso.");
    }

    public static T EnTransaccion<T>(Func<NpgsqlConnection, NpgsqlTransaction, T> accion)
    {
        using var c = Conexion.ObtenerConexion();
        using var t = c.BeginTransaction();
        var r = accion(c, t);
        t.Commit();
        return r;
    }
}
