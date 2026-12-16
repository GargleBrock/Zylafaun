namespace Zylafaun.Models
{
    // Precedence categories: lower value = higher priority
    public static class PrecedencePolicy
    {
        public const int FoundationPrecedence = 10;        // Tempo, key/mode (FOUNDATION layer)
        public const int Foundation = FoundationPrecedence; // Alias
        
        public const int StructuralPrecedence = 20;        // Progression, cadence, structural roles (STRUCTURAL layer)
        public const int Structural = StructuralPrecedence; // Alias
        
        public const int LocalPrecedence = 30;             // Local roles, motif application (LOCAL layer)
        public const int LocalRoleOrMotif = LocalPrecedence; // Alias
        
        public const int AdHoc = 40;                      // Ad hoc hints/overrides

        public const int DefaultLocalPrecedence = LocalPrecedence;
    }
}