using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Maps each <see cref="ModalFunction"/> to the elaborator responsible for realizing
    /// ductus of that function. The selector consults this registry after picking a ductus.
    ///
    /// Phase 1 default: all six functions are wired to identity stubs. Real neumatic
    /// elaborators replace entries one function at a time without changing the registry shape.
    /// </summary>
    public sealed class DuctusElaboratorRegistry
    {
        private readonly Dictionary<ModalFunction, IDuctusElaborator> _elaborators;

        public DuctusElaboratorRegistry(IEnumerable<IDuctusElaborator> elaborators)
        {
            if (elaborators is null) throw new ArgumentNullException(nameof(elaborators));
            _elaborators = new Dictionary<ModalFunction, IDuctusElaborator>();
            foreach (var e in elaborators)
            {
                if (e is null) continue;
                _elaborators[e.TargetFunction] = e;
            }
        }

        /// <summary>Build a registry pre-populated with the six Phase 1 identity stubs.</summary>
        public static DuctusElaboratorRegistry CreateDefault() => new(new IDuctusElaborator[]
        {
            new InitiumIdentityElaborator(),
            new TenorIdentityElaborator(),
            new FlexIdentityElaborator(),
            new MediatioIdentityElaborator(),
            new PhraseBodyIdentityElaborator(),
            new TerminatioIdentityElaborator(),
        });

        public IDuctusElaborator Get(ModalFunction function)
        {
            if (!_elaborators.TryGetValue(function, out var elaborator))
                throw new InvalidOperationException($"No elaborator registered for {function}.");
            return elaborator;
        }

        public bool TryGet(ModalFunction function, out IDuctusElaborator elaborator)
            => _elaborators.TryGetValue(function, out elaborator!);
    }
}
