# Journal — générateur WGSL 100 % Fable

Suivi du chemin « 100 % Fable » : frontend DSL + IR + assembleur WGSL compilés par
Fable, exécutés dans le navigateur, en parallèle du chemin hébergé FShade.WGSL
(`Sites/webgpu-playground/tools/ShaderGen`). La discussion de cadrage (plan en
phases, volumétrie mesurée dans la source FShade) est dans l'historique de
conversation Zed de décembre 2026 ; ce fichier est la source de vérité du terrain.

## Décisions

| # | Décision | Motif |
|---|---|---|
| D1 | Handles d'expressions typés au runtime (`Dsl.E`), validation à la construction | Le spike juge d'abord l'ergonomie ; le typage SRTP (shim `static member CType`) reste candidat phase 3 |
| D2 | Opérateurs en forme de mots (`add`, `mul`, `lerp`, `clamp`) | Lisibilité jugeable immédiatement ; glyphes revus phase 3 — dépassé par D8 pour `+ - * /` |
| D3 | `CIntrinsic` réduit à `{ intrinsicName }` | Les champs `tag : obj`/`additional : obj` de FShade n'ont pas de sens côté Fable |
| D4 | Pas de décorations uniform/paramètre pour l'instant | Rien dans le corpus spike n'en a besoin ; les buffers de stockage arrivent avec la phase qui les consomme |
| D5 | Cas IR élagués : `CPointer`/`CAddressOf`/`CDebugPrintf`, `CRaytracingDataDef`, `CRArray`, littéraux `CString`/`Null` | Hors périmètre vertex/fragment ; réintégrés au besoin, listés pour le port phase 2 |
| D6 | Le micro-émisseur n'est pas l'assembleur porté | La parité de texte avec FShade.WGSL est un objectif de test d'or de phase 2, pas une propriété du spike |
| D7 | Emplacement : `src/Wgsl` du dépôt `webgpu`, hors `src.slnx` jusqu'au verdict ; dépôt à part seulement après la phase 2 | CI du package de bindings non perturbée ; décision « dépôt séparé vs FShade » tranchée en décembre 2026 : séparé |
| D8 | Opérateurs symboliques `+ - * / ~-` en membres statiques de `E` ; formes mots conservées comme alias inline | La résolution de surcharge ordinaire suffit (précédents F# de DU symboliques) ; pas de SRTP, donc pas de trait call Fable (#2468 écarté) ; WGSL émis byte-identique à la forme mots, exécution deno vérifiée |
| D9 | Périmètre du port phase 2 : samplers, textures, storage buffers, décorations de paramètres et uniform sont élagués ; `ShaderStage` réduit à 5 cas | Corpus vertex/fragment sans sampler ; chaque suppression est marquée `unsupported` ou supprimée en branche morte, tracée par `// PORT-NOTE` dans le code |
| D10 | Nom d'entrée : dans le port, le préfixe de stage voyage dans `cEntryName` (`vs_main`) et `emitEntry` le retire avant de reformer `vs_main` ; côté hébergé le stage est dans `EntryDecoration.Stages` avec le nom nu `main` | Les deux chemins émettent le même nom ; contrat des fixtures du test d'or |
| D11 | Backend porté dans son propre projet `src/Wgsl.Backend`, hors du projet Fable `src/Wgsl` | La parité byte se prouve sur .NET (phase 2) ; Fable refuse l'héritage de `NotSupportedException` et les formats non shimmed sont à vérifier — compatibilité Fable = porte d'entrée de la phase 3, spike vert pendant toute la phase 2 |
| D12 | `dot`/`cross` du DSL émettent les nœuds IR `CDot`/`CCross`, pas d'intrinsics nommés | L'assembleur (hôte comme port) ne connaît `dot` que via `CDot` (émis en `dot(...)` littéral) ; la table d'opérations n'a pas de chemin nommé pour `dot` — découvert en phase 3 quand le corpus starry a traversé le port |
| D13 | Oracle du spike dans `golds/` : texte émis par le port sur .NET, committé ; `-t Spike` byte-compare la sortie Fable/deno contre cet oracle | Le port Fable et le port .NET tournent sur le même builder partagé (`spike/StarryBackground.fs`, compilé aussi par le golden test) ; l'oracle fixe la parité Fable ↔ .NET, la parité hôte reste le test d'or |
| D14 | Compute et storage passent par l'IR du port : `CType.CPointer` (émis `array<T>`), `CUniform` enrichi de `cUniformBuffer`/`cUniformAccess` (`Read`/`Write`), bindings storage attribués après les uniform buffers, `LocalSize(x,y,z)` en décoration d'entrée | Le port émettait déjà bindings/storageExpr/workgroup_size/builtins compute ; seul le porteur IR manquait. Pas besoin du drapeau `compute` de `Layout.build` côté hôte : `SharedMemory` est rejeté avant son usage |
| D15 | Textures et samplers reviennent dans l'IR du port : `CType.CImage`/`CSampler`, `Shader.Texture`/`Sampler`/`sampleLevel`, bindings placés après uniform buffers et storages, triés par nom (textures avant samplers) ; `Shader.Fn` ajoute les fonctions de module non inlinées (corps exécuté en portée ouverte, renvoie une fermeture `E list -> E` qui émet un `CCall`) | flower échantillonne une texture de bruit et partage quatre fonctions (`uvSmooth`/`getRand`/`texh`/`texcube`) que l'hôte n'inline pas ; l'élagage D9 se relève au fil du corpus |

## Avancement

| Phase | Contenu | Statut |
|---|---|---|
| 0 | Spike frontend : fond étoilé écrit en DSL, IR construite et émise via Fable | **Fait** — verdict de lisibilité favorable (2026-12-18) |
| 1 | Squelette IR portable | Fait en sous-ensemble (subset vertex/fragment) ; alignement complet avec FShade différé après verdict |
| 2 | Port de `FShade.WGSL` (≈ 4,4 kloc) + test d'or byte-identique | **Fait** — port complet hors samplers (D9), 4 fixtures byte-identiques au premier run ; reste un corpus large (starry) et les formes `opArgs` à réordonnancement |
| 3 | Frontend complet + iface + validation Dawn dans le navigateur | **Fait** — tous les samples portés sauf water (WGSL brut à dessein) et poststack (exclu) : starry (3), ocean (6), lsystem (3), flower (3, D15), raytrace (2 + HDR, structs de module) ; golden 23/23, `-t Spike` vert sur 18 paires ; reste l'iface côté hôte |
| 4 | Démos jumelles avec diff pixel vs site de référence | Pas commencé |
| 5 | Compute, hachage d'iface, passes IR | Optionnel |

## Journal

### 2026-12-19 — le générateur devient un paquet Fable (Fable.Wgsl)

Pour que la CI Pages du playground se passe du checkout frère, `src/Wgsl` et `src/Wgsl.Backend` sont devenus des paquets sources Fable : mêmes métadonnées et même layout `fable/` que `Fable.Browser.WebGPU` (le `fsproj` réel est packé dans `fable/`, Fable n'accepte un paquet source que s'il y trouve un `fsproj` ; la `ProjectReference` backend→Wgsl reste dans le paquet et se résout par le graphe du consommateur, le patron Fable.React). Versions 0.1.0, packées dans `nupkg/` :

```sh
dotnet pack src/Wgsl/Wgsl.fsproj -c Release -o nupkg
dotnet pack src/Wgsl.Backend/Wgsl.Backend.fsproj -c Release -o nupkg
```

Le playground (branche `port-fable-generator`) consomme désormais ces paquets via paket (groupe Main, source `local-packages` en attendant nuget.org), et les builders de shaders des démos sont vendus dans `samples/shaders/` (copies des fichiers `spike/`, qui restent ici). Vérifié : build `Docs` complet vert, smoke test starry à 60 fps avec le JS émis depuis les paquets, recompile du repl ok.

Le même jour, publication réelle sur nuget.org via **trusted publishing** (plus de clé API) : les métadonnées de pack et la CI sont commitées sur `main` (`b7cdad2`), `publish.yml` remplace GitHub Packages par un échange du jeton OIDC de GitHub Actions contre une clé courte (`NuGet/login@v1`, `id-token: write`), et la policy côté nuget.org (`webgpu-ci-publish`, owner `fradav`, repo `webgpu`, workflow `publish.yml`, scopes *Push new packages* sur les trois IDs glob exacts) est active immédiatement — dépôt public, donc verrouillé par les IDs GitHub dès la création. Déclenchement par `workflow_dispatch` (le tag `v0.1.0` existe déjà) : `gh workflow run publish.yml -R fradav/webgpu -f version=0.1.0`. Trois pièges rencontrés et corrigés en chemin, chacun commité : (1) la gate dorée ne voyait pas FShade derrière le symlink `../../../FShade` que MSBuild déclarait absent sur le runner — le test prend maintenant la racine FShade d'une propriété `FShadeRoot` (défaut : le clone frère, inchangé en local), passée par `FSHADE_ROOT` ; (2) FShade met `.paket/` dans son `.gitignore`, donc le checkout CI n'a pas de `Paket.Restore.targets` — il faut un `dotnet tool restore && dotnet paket restore` dans le checkout avant de le builder par `ProjectReference` (même correction dans le `pages.yml` du playground) ; (3) côté playground, `paket restore --force` ne réécrit pas la section `remote: local-packages` du lock — il a fallu `mv local-packages` puis `dotnet paket update <pkg> --force` pour que les trois paquets se résolvent depuis nuget.org.

Résultat : `Fable.Wgsl`, `Fable.Wgsl.Backend` et `Fable.Browser.WebGPU` 0.1.0 en ligne ; le site du playground est publié par la branche `port-fable-generator` sur https://fradav.github.io/webgpu-playground/ (environnement `github-pages` : politique de branche ajoutée pour cette branche) ; smoke final starry relu sur le site publié : 60 fps, ciel complet. L'ancien workflow « Deploy demo site » du dépôt webgpu (site des démos hébergées) est retiré : les démos et leur site vivent dans les playgrounds.

### 2026-12-18 — repl : coloration F# et rapport d'erreurs structuré

Deux améliorations demandées sur le repl de la branche `port-fable-generator` (webgpu-playground). La textarea devient CodeMirror 5.65.18 vendorisé dans `repl/site/vendor/codemirror/` : le mode F# est `text/x-fsharp` fourni par `mllike.js` (`mode/fsharp/fsharp.js` n'existe pas en CM5), thème `material-darker`. Le rapport d'erreurs passe d'un panneau de log brut à des diagnostics structurés : le serveur parse les diagnostics du seul fichier utilisateur (`ReplShader.fs(l,c): … error|warning FSHARP: msg`), remplace les sauts de ligne souples `\x1d` et les blancs multiples par des espaces, et renvoie `diagnostics:[{line,col,severity,message}]` avec la réponse de `/api/compile`. La page marque la ligne fautive dans l'éditeur (`addLineClass`) et liste les items sous le canvas ; un clic y déplace le curseur, et les erreurs GPU non capturées rejoignent la liste sous l'étiquette `webgpu`. Vérifié par extraction DOM (`status`, texte exact des items) puis capture : le shader par défaut est revenu à l'état vert et l'image de doc `samples/docs/img/repl.png` a été refaite sur la nouvelle interface.

Retour utilisateur : « pas très lisible en thème dark ». Sonde DOM : l'éditeur portait la classe `cm-s-default` — l'option `theme` n'avait jamais été passée à `CodeMirror()`, donc la palette de `codemirror.css` (pensée pour fond blanc : commentaires `#a50`, variables noires sur notre fond marine) servait seule, et le `material-darker.css` vendorisé était inutile. Corrigé par `opts?theme <- "material-darker"` dans `ReplHost.fs`, plus des overrides dans `index.html` à la spécificité du thème (le thème impose son `#212121`) pour garder la palette marine de la page et éclaircir les commentaires du thème (`#545454`, trop sombres pour le long bloc de contrat) en ardoise italisée. Vérifié par couleurs calculées (`cm-s-material-darker`, commentaires `rgb(138,166,189)`, fond `rgb(8,22,34)`) et relecture de la capture ; image de doc refaite et Docs relancé.

### 2026-12-18 — démo suivante sur la voie 100 % Fable : le repl live (playground)

Branche `port-fable-generator` de webgpu-playground : poststack est partie en
archive (`archive/poststack/`, la démo faisait vivre la pipeline hébergée à elle
seule) et un septième chapitre la remplace : un repl de shader live
(`repl/`, serveur dans `tools/ReplServer/`, cible FAKE `-t Repl`, page servie
sur 127.0.0.1:8902). L'éditeur POSTe le fichier entier, le serveur relance
`dotnet fable repl/Repl.fsproj` (≈ 1 s chaud, references directes vers
`src/Wgsl` + `src/Wgsl.Backend` de ce dépôt), et la page importe l'URL fraîche
`/out/ReplShader.js?v=N` puis permute le pipeline sans recharger. Vérifié en
CDP : rendu animé (uniforme `time` écrit chaque frame), changement visuel après
modification du source, erreur de type remontée avec fichier:ligne
(`time * 1.5` → « 'float' is not compatible with type 'E' » — la règle des
opérateurs D8 devient un argument d'expérience utilisateur, pas seulement un
choix d'IR).

Découverte côté host : l'assembleur trie les champs du buffer uniform par nom
(`frame, mouse, resolution, time` sur le template), pas dans l'ordre de
déclaration — le host ne peut donc pas coder les offsets en dur. Le shader
exporte `host ()` (JSON plat `{ size; fields: [{name; offset; kind}] }`, lu
depuis `WGSLShader.iface.uniformBuffers`) et le host remplit **par nom**
(`time`/`frame` scalaires, `mouse`/`resolution` vec2, inconnus à zéro) : les
renommer ou en ajouter est sûr, changer leur type se voit (kind -1). Le host ne
référence pas le générateur — un shader cassé est un échec d'import, l'ancien
pipeline continue d'animer. HttpListener ne sait pas écouter `[::1]` : préfixe
IPv4 loopback seulement, l'URL des docs est en 127.0.0.1.

### 2026-12-18 — phase 3 close : raytrace porté, premier struct de module

`spike/RaytraceShaders.fs` (trace compute 8×8 avec rebonds miroirs sur sphères
analytiques + damier filtré par empreinte de pixel, present LDR exposition +
tonemap + gamma, present HDR brut). Premiers `Shader.Fn` à retourner un
struct (`Hit`) : les branches retournent le struct directement — `select` de
WGSL n'est pas défini sur les structs, donc pas de `condE` possible là où la
forme du code invitait à en mettre un. Les slots de boucle qui portent le
struct (`hit`, `shadow`) sont déclarés à la portée entrée avec la valeur de
débit (règle du Declare plat déjà vue au lsystem).

Le gold diff avec l'or du playground est sémantiquement ligne à ligne
(mêmes fonctions dans le même ordre, mêmes tests, même indice
`gid.y * w + gid.x`, même ordre des affectations de rebond) ; les écarts
restants sont les noms courts, les déclarations remontées à la portée de
fonction (sq/t0/t1 de sphereT) et le formatage des littérants.

Golden 23/23, `-t Spike` vert sur 18 paires. Navigateur : raytrace.html à
60 fps console propre (sphère miroir + reflections + damier anti-aliasé vers
l'horizon), sweep CDP des 6 sliders sans erreur.

Avec ceci, le port des samples du playground est complet sauf water (WGSL
brut à dessein dans la démo) et poststack (exclu du port).

Pièges d'écriture attrapés à la compilation, à garder en tête pour les
prochains builders : un `m.Add(...)` glissé dans une liste `m.Seq [...]` met
du `unit` dans une liste de `CStatement` (ajouter le statement directement) ;
les arguments de continuation (`m.If(cond, m.Seq [...], m.Nop)`) doivent
rester à la colonne du premier argument, pas descendre sous le `],`.

### 2026-12-18 — phase 3 suite ter : flower porté, D15 (textures, samplers, fonctions de module)

`spike/FlowerShaders.fs` (trois modules : hachures d'encre pilotées par la
luminance avec échantillonnage d'une texture de bruit, buffer de normales,
passe post sobel) ouvre le premier corpus hors DSL nu : c'est l'occasion de
lever l'élagage D9 sur les samplers/textures et d'ajouter les fonctions de
module. Le port émet maintenant `texture_2d<f32>`/`sampler` en bindings après
les storages (D15), et `Shader.Fn` déclare `uvSmooth`/`getRand`/`texh`/
`texcube` comme fonctions `fn` avant les entrées, exactement où l'hôte les
place — pas d'inlining.

Golden 20/20, `-t Spike` vert sur 15 paires Fable/deno byte-identiques : les
ajouts D15 (enregistrements, liste de bindings, fermetures `Fn`) tournent
sous Fable sans restriction nouvelle.

Leçons :

- deux enregistrements structurellement identiques (`WGSLTextureBinding`/
  `WGSLSamplerBinding`) : l'inférence F# résout les `List.map` des deux
  partitions du layout sur le type défini en dernier, sans erreur — il faut
  annoter les deux. Le bug était silencieux : les samplers portaient le type
  des textures jusqu'à l'émission.
- les fermetures `Fn` s'appellent en forme liste (`texh [ p; lum ]`) ; un
  appel `texh p lum` compile en FS0003 sur `E`, message obscur.
- l'hôte est beaucoup plus agressif à l'optimisation (CSE, inlining
  d'expressions, `fs_main` plié en une expression) : le diff texte avec l'or
  `samples/generated` est grand, les bindings/offsets/locations et chaque
  constante identiques. L'or du playground reste l'oracle sémantique, pas le
  texte.
- littéraux : l'hôte écrit `0.6000000238418579` (littéral arrondi f32), le
  port `0.6` — même valeur analysée en WGSL, la différence de formatage est
  acceptée.

Vérification navigateur (playground, branche port-fable-generator) : le rendu
par défaut est identique à l'original (diff pixel max 6/255, 5,6e-6 de
pixels différents, bbox = compteur fps seul) et le sweep CDP des 21 sliders
lil-gui (dont hatch scale, exposure, outline, caméra) passe sans aucune
erreur console. Note d'outillage : lil-gui rend ses contrôleurs nombre en
`input type=text` dans `div.controller.number` — les sélecteurs
`input[type=number]` ne trouvent rien.

### 2026-12-18 — phase 3 suite bis : ocean (6 passes) et lsystem (3 passes) portés

`spike/OceanShaders.fs` (six modules : background, lines, surface, interior,
glass, shafts) et `spike/LSystemShaders.fs` (build : expansion de grammaire
dans bufA/bufB puis tortue ; animate : marche de chaîne matrice 2×2 + vent ;
render : quads instanciés ajustés sur les bornes) rejoignent les golden tests
(17/17) et le `-t Spike` (12 paires Fable/deno byte-identiques). Vérification
navigateur : ocean complet 60 fps sur Chrome headless (CDP), console propre.

Le lsystem valide le câblage multi-passes avec buffers de stockage partagés
entre passes (segments/animated écrits en compute, relus au vertex) : les
bindings du port (uniform 0, storages triés par nom ensuite) correspondent
d'office aux métadonnées du playground — `meta` est sanitizé `_meta` comme
l'hôte, et le tri se fait sur le nom d'origine, d'où l'ordre bounds, bufA,
bufB, meta, segments, stack attendu par la démo.

Leçons d'écriture de builders, toutes deux attrapées en relisant l'or avant
le navigateur :

- les affectations séquentielles d'un même bloc sont évaluées dans l'ordre
  émis : quand plusieurs variables mutables se mettent à jour en fonction de
  leurs anciennes valeurs (rotation 2×2), il faut des variables tampons
  déclarées au niveau entrée — les expressions F# partagées ne protègent pas,
  elles référencent les variables par nom dans le WGSL émis.
- les constantes signées se lisent dans l'or : le hôte écrit `ty - 0.95` ; une
  double négation dans le port (`ty - (-0.95)`) décale tout l'arbre sans
  erreur de validation. Relire chaque constante contre le `code` généré du
  playground, pas contre le souvenir du source F# hôte.

Pas de nouveauté IR : les deux demos tiennent dans le DSL existant
(`smoothstep`/`reflect`/`length`/`Discard` dataient du starry).

### 2026-12-18 — phase 3 suite : passes compute + storage, le starry complet porté

Extension de l'IR pour le compute et les buffers de stockage (D14) :
`CPointer` restauré dans le port et émis `array<T>`, `CUniform` porteur du
scope (`cUniformBuffer = Some "StorageBuffer"`) et de l'accès
(`cUniformAccess`), partition storage du layout refaite façon hôte (bindings
après les uniform buffers : binding 0 = uniformes, binding 1 = `stars`),
`LocalSize` en décoration. Côté DSL : `Compute`, `Storage`/`StorageRW`,
`storageAt`/`storagePut`, `Struct`/`ctor`/`field`, `toF32`/`toI32`, builtins
compute (`globalInvocationId` etc.), `ForVar`/`Assign`/`Out`.

Deux builders partagés de plus : `spike/StarryBuild.fs` (le compute qui remplit
le buffer d'étoiles) et `spike/StarryStars.fs` (billboards additifs en vs+fs),
ports fidèles de `tools/ShaderGen/Starry.fs`. Golden **8/8** (6 fixtures +
deux oracles de spike), `-t Spike` byte-identique sur les trois paires
(background, build, stars) en Fable/deno.

Faits de parcours : le `Declare` du DSL est de portée entrée — un `let` écrit
dans le corps d'une boucle est hoisté avant elle et référencerait la variable
de boucle avant sa déclaration ; les expressions dépendant de la boucle
(`rk` du build) restent donc des expressions F# inlinées à l'usage. Les
instructions de premier niveau (`If`, `For` construits à la main) doivent être
passées par `m.Add` dans un corps `unit -> unit`. Ombrement des helpers du
DSL : la variable de boucle `i` masque `Dsl.i` (nommée `ix`), idem `m'` et
`cross'`.

Playground (branche `port-fable-generator`) : les modules WGSL du build et des
étoiles sont remplacés par l'assemblage in-app des deux builders, comme le
background déjà porté ; les métadonnées de `samples/generated/` (offsets,
bindings, tailles) restent la source des bind groups — le layout std140 étant
entièrement déterminé par l'ordre des champs et cet ordre est identique,
elles s'appliquent au texte porté sans changement. Vérification Safari : étoiles
rendues via le nouveau chemin (halos, pics de diffraction, couleurs), barre
d'état `196k → 65k stars` après changement du slider (le compute porté reconstruit
bien le buffer), exposure et harmonique réactifs, aucune erreur console.

### 2026-12-18 — phase 3 ouverte : le générateur tourne dans le navigateur

Trois corrections de compatibilité Fable dans le backend : héritage de
`WGSLUnsupportedException` passé de `NotSupportedException` à `Exception`
(Fable refuse la dll-reference ; jamais catché par type), `RegexOptions.Compiled`
retiré (cache JIT seulement, motif valide en ECMAScript), écriture de fichier
via `Deno.writeTextFileSync` sous `#if FABLE_COMPILER`.

Le runner du spike n'utilise plus le micro-émisseur : il assemble via
`Wgsl.Backend.Assemble.assemble`. Le builder starry est devenu un fichier
partagé (`spike/StarryBackground.fs`) compilé à la fois par le runner Fable et
par le golden test (D13). Golden 5/5 avec l'oracle `golds/starry_spike.wgsl`
(112 932 caractères) ; `-t Spike` transpile, exécute sous deno et byte-compare
: **sortie du navigateur byte-identique à l'oracle .NET**, premiers coups de
`ToString("R")` et regex sous Fable concluants sur tout le corpus starry.

Faits de parcours : `dot`/`cross` du DSL passaient par un intrinsic nommé
inconnu de l'assembleur → D12 ; l'IR du spike émise par l'assembleur porté fait
112 932 caractères contre 113 467 pour le micro-émisseur (textes différents,
ce n'est pas une régression — le micro-émisseur n'est plus la voie official).

Reste de la phase 3 : validation Dawn du texte porté dans le navigateur, puis
port d'un sample du playground sur cette voie (branche `port-fable-generator`
de webgpu-playground).

Correctif découvert au passage : le runner écrivait `gl_VertexIndex`/
`gl_Position` (noms du micro-émisseur) — le backend porté ne reconnaît que
`VertexId` (builtin `vertex_index`) et `Positions` (builtin `position`). Sans
ça la passe VS sortait une position en `@location` et WebGPU rejetait le
pipeline (« a vertex shader must include the 'position' builtin »), fond noir.
Le builder `StarryBackground.fs` utilise maintenant `VertexId`/`Positions` ;
l'or et le spike régénérés (112 941 caractères, toujours byte-identiques
Fable ↔ .NET, golden 5/5). Premier sample porté validé dans Safari : la passe
de fond (nebuleuse) rend et réagit au slider de turbulence via la voie 100 %
Fable.

### 2026-12-18 — phase 2 : port de l'assembleur, test d'or 4/4

Port mécanique de `FShade.WGSL` vers `src/Wgsl.Backend` (deux sous-agents en
parallèle avec règle de fidélité verbatim sur toute chaîne émise, plus
`WgslTypes.fs` à la main) :

| Fichier | Source |
|---|---|
| `WgslKeywords.fs` | `Keywords.fs` (liste des mots réservés identique, `unsupported`) |
| `WgslConfig.fs` | `Config` + `defaultConfig` |
| `WgslTypes.fs` | `Types.fs` sans samplers/textures ; `ShaderStage` 5 cas |
| `WgslIntrinsics.fs` (1 931 l.) | `Intrinsics.fs` : 98 entrées de table, 1 257 clés régénérées byte-identiques aux quotations d'origine ; `MethodTable` porté avec identité textuelle (`MethodInfo { fullName }`) sans réflexion |
| `WgslAnalysis.fs` / `WgslLayout.fs` / `WgslEmit.fs` / `WgslAssemble.fs` | les 4 modules de `Assembler.fs`, `assemble` public |

Chaque écart au source est un commentaire `// PORT-NOTE` dans le fichier
(samplers élagués D9, `CIntrinsic` réduit D3, cas IR élagués D5, décorations
absentes D4, `stageOf` par préfixe D10, `V3i` → tuples).

Découverte de découpage (D11) : le backend porté vit dans son propre projet
`src/Wgsl.Backend`, hors du projet Fable `src/Wgsl`. Premier run Fable du
spike avec le backend dedans : `error FABLE: Cannot reference entity from
.dll reference` sur l'héritage de `NotSupportedException` ; s'y ajoutent
`RegexOptions.Compiled` et `ToString("R", CultureInfo.InvariantCulture)`, non
vérifiés sous Fable. La parité d'octets se prouve sur .NET (phase 2), la
compatibilité Fable est la porte d'entrée de la phase 3 — le spike reste vert
pendant toute la phase 2.

Harnais du test d'or : `tests/Wgsl.Golden.Tests` (net10.0, Expecto/MTP, hors
globe `Test` pour ne pas casser la CI — il exige le clone FShade à côté du
dépôt, en `ProjectReference` croisée car FShade.WGSL n'est pas sur NuGet).
La table `Assemble` étant `internal` côté hôte, l'appel passe par réflexion.
Cible FAKE : `-t Golden`.

Corpus (IR fabriquée des deux côtés, même structure) :

1. vs+fs : bloc uniforme, builtin `VertexId`, `Positions`, varyings écrits par
   le vertex et relus par le fragment (chemin `vertexOutputs`), swizzles ;
2. fonction de module + `CCall` arithmétique ;
3. intrinsic nommé `clamp` + `if` sur les sorties ;
4. flow : boucle `for`, `switch` sur uniforme i32, `discard`, uniforme `mat44`
   × `CMulMatVec`, `normalize` vec3, swizzle multi-composants.

Résultat : 4/4 byte-identiques dès la première exécution (`-t Golden` vert).

Faits de parcours :

- La découverte des deux agents d'un même piège F# : `Wgsl.Backend` ne voit
  pas `Wgsl` sans `open Wgsl` — le namespace parent n'est pas implicite.
- `dotnet build src/Wgsl.Backend/Wgsl.Backend.fsproj` : 0 erreur ; 2 warnings
  FS0026 laissés volontairement dans `WgslAssemble.fs` (règles de décoration
  inatteignables, conservées pour la fidélité structurelle à l'hôte).
  `dotnet build src/Wgsl/Wgsl.fsproj` : 0 erreur, 0 warning.
- Le paquet NuGet `FShade.WGSL` n'existe pas encore (404 flatcontainer) : le
  test d'or rejouera contre la source locale tant que la release n'est pas là.

Reste pour la suite : formatage des flottants côté Fable (`ToString("R")`
vérifié .NET seulement — première priorité phase 3), intrinsics à
réordonnancement d'arguments (`lerp`/`clamp` méthode, `opArgs` réduit D3),
corpus large (starry via l'effet hébergé — attendus différents du hand-IR,
donc fichier golden engendré une fois et committé), Dawn sur le texte porté
(phase 3), et basculer le spike du micro-émisseur vers `Wgsl.Backend.Assemble`.

### 2026-12-17 — phase 0 terminée (techniquement)

Mis en place dans le dépôt `webgpu` :

- `src/Wgsl/Ast.fs` — IR portée depuis `FShade.Imperative/Ast.fs` (`CType` :46,
  `CExpr` :354, `CStatement` :794, `CModule` :1019), sans réflexion, sans
  Aardvark. `CLiteral` d'origine ne contient que des primitifs : les vecteurs
  passent par `CNewVector`, la portabilité des constantes est donc gratuite.
- `src/Wgsl/Dsl.fs` — handles `E`, règles de types par opération (broadcast de
  scalaire, `mul` matrice×vecteur → `CMulMatVec`, `dot` → scalaire, swizzle
  mono-composant → scalaire), builder `Shader` qui assemble `CModule` en
  évaluant les corps de stage comme du F# ordinaire.
- `src/Wgsl/Emit.fs` — micro-émisseur WGSL (types, expressions parenthésées,
  `select` pour `CConditional`, structs d'entrée/sortie avec `@builtin`/
  `@location`, bloc `var<uniform>`, `var mut` seulement si écriture).
- `spike/StarryBackgroundSpike.fs` — le fond du ciel étoilé
  (`Sites/webgpu-playground/tools/ShaderGen/Starry.fs`, lignes 55–249) réécrit
  en DSL : `sstep`, `octave`, `swirl`, `spinSky`, `hash31`, `vnoise`, `fbm`,
  `vs_main` (triangle plein écran), `fs_main` (7 uniforms).
- `src/Wgsl/Wgsl.fsproj`, `spike/WgslSpike.fsproj` (+ `paket.references`,
  `Fable.Core` du groupe Main déjà locké — `paket.lock` non modifié).
- Cible FAKE : `dotnet run --project Build.fsproj -- -t Spike`
  (transpile Fable + `deno run`). `build/` ajouté au `.gitignore`.

Validé : build .NET netstandard2.0, transpile Fable 5.28.0, exécution deno,
inspection structurelle du WGSL (2 entrées, 7 uniforms, 113 467 caractères).
Non validé à ce stade : compilation Dawn du texte (phase 3), diff pixel, test
d'or vs hébergé (phase 2).

Faits de parcours :

- Le checker de types du DSL a tué la construction sur un vrai bug de
  transcription (swizzle mono-composant typé `vec1` au lieu du scalaire) :
  validation à la construction = pas de shader mort silencieux. Argument
  direct pour D1 tel que joué.
- Le builder eager ne crée pas de `CDeclare` pour les `let` F# du helper :
  chaque usage d'un intermédiaire non déclaré est dupliqué dans le texte émis
  (l'héritage des devis inline ; le chemin hébergé, lui, déclarait un temp par
  `let` de quotation). Candidat phase 3 : auto-`CDeclare` des nœuds partagés lu
  ≥ 2 fois par comptage d'occurrences sur l'IR.
- Traps F# rencontrés : `base` et `sig` réservés ; swizzle WGSL interdit sur
  expression non atomique (le micro-émesseur parenthèse, le build côté hébergé
  s'appuie sur les temps déclarés) ; `string` de float sans décimale → append
  `".0"` pour rester du f32 lisible par WGSL.

### 2026-12-18 — D8 : opérateurs symboliques sur `E`

Question du départ : les opérateurs en forme de mots sont-ils le prix de
l'absence de quotations ? Non. Dans les quotations FShade, `v * c` est la
méthode statique `( * )` de `V3f` ; la quotation capture un appel déjà résolu
par la résolution de surcharge ordinaire. Un DSL eager a le même mécanisme.
Précédents F# sans quotations : bmitc.me/articles/symbolic-expressions-in-fsharp,
paulor.land/writing/introducing-symbolic-algebra.

- `Dsl.fs` : `static member (+) (-) ( ~- ) (/) ( * )` sur `E`, logique de
  `join` déplacée avant le type ; les formes mots (`add`, `sub`, `mul`, `div`,
  `neg`) deviennent des alias `inline` vers les opérateurs. `mulMat` nommé
  conservé (chemin mat×mat explicite, indépendant du dispatch par type des
  opérandes).
- `spike/StarryBackgroundSpike.fs` : tous les sites d'expression réécrits en
  forme symbolique (`v * c + cross k v * s + k * (dot k v) * (f 1.0 - c)`),
  arbres IR conservés à l'identique (gauche-associativité et ordre des
  opérandes vérifiés à la transcription).
- `arity` (code mort) supprimé au passage : il référençait `E` avant son type.

Validé : build .NET 0 avertissement, transpile Fable 5.28.0 sans erreur,
exécution deno (la statique émise se résout à l'exécution — la preuve demandée
avant de promettre le mécanisme), `diff` vide entre le WGSL avant/après
(113 467 caractères, `/tmp/spike_before.wgsl` vs `/tmp/spike_after.wgsl`).

Ce que D8 n'est pas, et où est la suite : le contrôle de formes reste à
l'exécution (jointure dans `join`), comme avant. Palier 2 candidat (phase 3) :
`E<'T>` fantôme portant la forme WGSL, `static member (+) : E<'T> * E<'T> ->
E<'T>` pour le contrôle compilation des opérandes de même forme, promotions
hétérogènes restant nommées — toujours sans SRTP. Palier 3 (matrix de
promotions par dispatcheurs SRTP, style Bumblebee) : derrière une porte de
compilation seulement, zone « Cannot resolve trait call » de Fable #2468. Les
math génériques par interfaces à membres statiques abstraits (`IAdd<'T>`) sont
cassées dans le Fable amont 5.24 (fickl #78) ; statut en 5.28 non vérifié, pas
de pari là-dessus.

### Verdict de l'utilisateur (phase 0) — favorable, 2026-12-18

Comparaison faite entre :

- cible hébergée : `Sites/webgpu-playground/tools/ShaderGen/Starry.fs` (l. 55–249)
- DSL Fable : `spike/StarryBackgroundSpike.fs`

Verdict : « C'est très bien! », sur la version symbolique (D8). Le critère de
meurtre n'est pas atteint : le chemin hébergé et le chemin Fable restent tous
les deux en lice, la phase 2 est débloquée.

### Prochain pas (si verdict favorable)

1. Phase 2 : porter `Assembler.fs`/`Intrinsics.fs`/`Types.fs`/`Keywords.fs` de
   FShade.WGSL ; premier test d'or sur des IR fabriquées des deux côtés.
2. Promouvoir `src/Wgsl` dans `src.slnx`, nommer le package, puis scinder le
   dépôt proprement dit.
3. Cible Build : tests Expecto Fable pour les tests d'or (groupe Test).
