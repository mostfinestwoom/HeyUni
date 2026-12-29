namespace HeyUni.Domain;

public sealed record University(string Code, string Name);
public sealed record CareerArea(string Area, string[] Careers);

/// <summary>
/// Universidades y carreras que se pueden elegir. Es una ayuda para escribirlas igual, no una verificación.
/// Universidades: directorio de universidadesni.com, consultado el 29 de diciembre de 2026.
/// El código forma parte del identificador de cada cuenta: se pueden añadir, pero no cambiar ni quitar los existentes.
/// </summary>
public static class AcademicCatalog
{
    public static University[] Universities { get; } =
    [
        new("bicu", "Bluefields Indian and Caribbean University (BICU)"),
        new("keiser", "Keiser University"),
        new("laau", "La American University (LAAU)"),
        new("uam", "Universidad Americana (UAM)"),
        new("uach", "Universidad Autónoma de Chinandega (UACH)"),
        new("unica", "Universidad Católica Redemptoris Mater (UNICA)"),
        new("ucn", "Universidad Central de Nicaragua (UCN)"),
        new("ucem", "Universidad Centroamericana de Ciencias Empresariales (UCEM)"),
        new("ucc", "Universidad de Ciencias Comerciales (UCC)"),
        new("ucm", "Universidad de Ciencias Médicas (UCM)"),
        new("ulam", "Universidad de las Américas (ULAM)"),
        new("uraccan", "Universidad de las Regiones Autónomas de la Costa Caribe Nicaragüense (URACCAN)"),
        new("udem", "Universidad de Managua (UdeM)"),
        new("umo-jn", "Universidad de Medicina Oriental Japón-Nicaragua (UMO-JN)"),
        new("unitec", "Universidad de Tecnología y Comercio (UNITEC)"),
        new("univalle", "Universidad del Valle (UNIVALLE)"),
        new("unicit", "Universidad Iberoamericana de Ciencia y Tecnología (UNICIT)"),
        new("uniav", "Universidad Internacional Antonio de Valdivieso (UNIAV)"),
        new("unides", "Universidad Internacional para el Desarrollo Sostenible (UNIDES)"),
        new("unijjar", "Universidad Jean Jacques Rousseau (UNIJJAR)"),
        new("anunciata", "Universidad La Anunciata"),
        new("uml", "Universidad Martín Lutero (UML)"),
        new("una", "Universidad Nacional Agraria (UNA)"),
        new("unan-leon", "Universidad Nacional Autónoma de Nicaragua, León (UNAN-León)"),
        new("unan-managua", "Universidad Nacional Autónoma de Nicaragua, Managua (UNAN-Managua)"),
        new("uncsm", "Universidad Nacional Casimiro Sotelo Montenegro (UNCSM)"),
        new("uni", "Universidad Nacional de Ingeniería (UNI)"),
        new("unflep", "Universidad Nacional Francisco Luis Espinoza Pineda (UNFLEP)"),
        new("unm-rma", "Universidad Nacional Multidisciplinaria Ricardo Morales Avilés (UNM-RMA)"),
        new("unpggl", "Universidad Nacional Padre Gaspar García Laviana (UNPGGL)"),
        new("unp", "Universidad Nacional Politécnica (UNP)"),
        new("ucyt", "Universidad Nicaragüense de Ciencia y Tecnología (UCYT)"),
        new("utc", "Universidad Técnica de Comercio (UTC)"),
        new("ulsa", "Universidad Tecnológica La Salle (ULSA)"),
        new("utm", "Universidad Thomas More (UTM)"),
        new("otra", "Otra universidad")
    ];

    public static CareerArea[] Careers { get; } =
    [
        new("Computación e ingeniería", ["Ingeniería en Sistemas", "Ingeniería en Computación", "Ingeniería de Software", "Ingeniería Civil",
            "Ingeniería Industrial", "Ingeniería Electrónica", "Ingeniería Eléctrica", "Ingeniería Mecánica", "Ingeniería Química", "Telecomunicaciones"]),
        new("Arquitectura y diseño", ["Arquitectura", "Diseño Gráfico", "Diseño de Interiores", "Diseño de Modas"]),
        new("Economía y negocios", ["Administración de Empresas", "Contabilidad y Finanzas", "Economía", "Mercadotecnia", "Banca y Finanzas",
            "Negocios Internacionales", "Turismo y Hotelería"]),
        new("Salud", ["Medicina", "Enfermería", "Odontología", "Farmacia", "Psicología", "Nutrición", "Fisioterapia", "Bioanálisis Clínico", "Optometría"]),
        new("Derecho y ciencias sociales", ["Derecho", "Relaciones Internacionales", "Comunicación Social", "Trabajo Social", "Sociología", "Ciencias Políticas"]),
        new("Educación y humanidades", ["Pedagogía", "Educación Infantil", "Inglés", "Lengua y Literatura", "Historia", "Filosofía", "Teología"]),
        new("Ciencias", ["Matemática", "Física", "Química", "Biología", "Estadística"]),
        new("Agro y ambiente", ["Ingeniería Agronómica", "Medicina Veterinaria", "Zootecnia", "Ingeniería Forestal", "Ingeniería Ambiental", "Biología Marina"]),
        new("Otra", ["Otra carrera"])
    ];

    public static University? Find(string? code) => Array.Find(Universities, item => item.Code == code);
    public static bool HasUniversity(string name) => Array.Exists(Universities, item => item.Name == name);
    public static bool HasCareer(string name) => Array.Exists(Careers, area => area.Careers.Contains(name));
}
