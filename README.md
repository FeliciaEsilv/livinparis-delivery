# LivinParis Delivery

Application **LivinParis** (plats, commandes, livraisons dans le métro parisien) livrée selon l'architecture des TD0 à TD6 :
`navigateur → proxy Nginx (127.0.0.1:8080) → API C# (.NET 8) → PostgreSQL`, secret par fichier, image non-root publiée
sur GHCR et déployée **par digest**, avec rollback.

> **Statut honnête** : ces fichiers ont été écrits sans pouvoir exécuter .NET, Docker ni PostgreSQL.
> Ont été réellement exécutés : la syntaxe de tous les scripts Bash, la validité YAML, le validateur de définitions
> et son test de rejet, le rejet d'un tag mutable par `deploy.sh`, et la connexité du réseau du métro (245 stations).
> **Tout le reste est à tester chez toi, dans l'ordre ci-dessous** ; envoie-moi les messages d'erreur tels quels.

## 1. Arborescence

```
compose.yaml  Dockerfile  .dockerignore  .gitignore  .gitattributes  .env.example
versions.env  release.env                   <- pins d'images ; digest de l'image à déployer
db/init/001-schema.sql  002-demo-data.sql   <- schéma PostgreSQL + données FICTIVES
nginx/nginx.conf                            <- ton proxy (port 8000, DNS dynamique)
scripts/  course-env.sh smoke.sh regression.sh verify_runtime_contract.sh
          deploy.sh rollback.sh bootstrap.sh pin-images.sh
          validate-definitions.sh test-validate-definitions.sh
.github/workflows/container-delivery.yml
src/LivinParis.Api/                         <- l'API C# (Program.cs, Endpoints/, MetroGraph.cs, Data/arcs.tsv)
tests/LivinParis.Tests/                     <- tests unitaires xUnit
secrets/  (créé par bootstrap, ignoré par Git)     evidence/  deploy/state/  (ignorés par Git)
```

## 2. Prérequis

Windows : **WSL2 Ubuntu** + Docker Desktop (intégration WSL). Mets le dépôt **dans le système de fichiers WSL**
(`~/livinparis-delivery`), pas dans `/mnt/c/...` : les droits de fichiers (secret, scripts) n'y fonctionnent pas.
Il faut : `git`, `python3`, `curl`, `docker`. Les scripts exigent des fins de ligne LF (`.gitattributes` s'en charge).

## 3. Premier démarrage local

```bash
cd ~/livinparis-delivery
git init -b coursework && git add -A && git commit -m "projet initial"   # le SHA Git sert d'identité à l'image

# a) tests unitaires (SDK .NET exécuté dans Docker, rien à installer)
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0-bookworm-slim \
  dotnet test tests/LivinParis.Tests/LivinParis.Tests.csproj --nologo

# b) secret + volume (n'affiche jamais le mot de passe)
bash scripts/bootstrap.sh

# c) construire et lancer
export GIT_SHA="$(git rev-parse HEAD)"
export DELIVERY_API_IMAGE=delivery-api:local
docker compose -p docker-delivery up --detach --build --wait

# d) vérifier
bash scripts/smoke.sh
EXPECTED_GIT_SHA="$GIT_SHA" bash scripts/smoke.sh
bash scripts/regression.sh
bash scripts/verify_runtime_contract.sh
curl -s http://127.0.0.1:8080/api/plats | head -c 300; echo
```

Le schéma SQL n'est chargé **qu'au premier démarrage d'un volume vide** (`pg-data-livin`). Pour repartir de zéro :
`docker compose -p docker-delivery down` puis `docker volume rm pg-data-livin` puis `bash scripts/bootstrap.sh`.
Ne supprime pas l'ancien volume `pg-data` des TD.

## 4. Épingler les images par digest (exigence du cours)

```bash
bash scripts/pin-images.sh        # écrit DOTNET_SDK_IMAGE / DOTNET_RUNTIME_IMAGE avec @sha256:... dans versions.env
git add versions.env && git commit -m "pin des images .NET"
```
Si ton `versions.env` du cours existe déjà, garde-le et ajoute seulement les deux lignes `DOTNET_*` (et `TRIVY_IMAGE` si absente).

## 5. Publier un candidat (TD6)

1. Crée un dépôt GitHub **privé**, ajoute-le comme `origin`, pousse la branche `coursework`.
2. La CI valide, construit **une** image, la pousse sur `ghcr.io/<owner>/<repo>/delivery-api:<sha complet>`, génère SBOM + scan
   (sans socket Docker) et l'artefact `release` (`release.env`, `sbom.cdx.json`, `vulnerabilities.json`, `artifact-checksums.sha256`).
3. Télécharge l'artefact (`gh run download <run_id> --name release`), vérifie les sommes, fais approuver le **digest exact D**
   (`evidence/TD06/APPROVAL.md`), puis sur l'hôte Docker :
   ```bash
   bash scripts/deploy.sh "ghcr.io/<owner>/<repo>/delivery-api@sha256:<digest>"   # refuse tout tag mutable
   bash scripts/rollback.sh                                                         # retour au digest précédent P
   ```
   Pour un dépôt privé, un `docker login ghcr.io` temporaire (jeton `read:packages`) est nécessaire avant `deploy.sh`.
   L'état est dans `deploy/state/` : `current-image`, `previous-image`, `pending-image` (marqueur d'opération interrompue).

## 6. Correspondance avec les TD

| TD | Ce que ce dépôt fournit |
|---|---|
| TD1 | conteneur web épinglé : remplacé par le proxy Nginx du Compose |
| TD2 | `Dockerfile` multi-stage, UID 10001, labels OCI, `HEALTHCHECK`, port 8000 ; `/healthz` `/readyz` `/version` |
| TD3 | PostgreSQL privé, secret par fichier, volume nommé `pg-data-livin`, schéma `db/init/` (sauvegarde `pg_dump` à refaire sur cette base) |
| TD4 | `compose.yaml` 3 services, réseaux `edge` / `data` (interne), `nginx.conf` |
| TD5 | `cap_drop ALL`, `read_only`, `no-new-privileges`, limites ; `verify_runtime_contract.sh` ; SBOM/scan en CI |
| TD6 | CI, `deploy.sh`, `rollback.sh`, `validate-definitions.sh` (+ test de rejet) |

## 7. Routes de l'API (JSON en snake_case)

`GET /healthz` · `GET /readyz` · `GET /version` ·
`GET|POST /api/plats` · `GET|DELETE /api/plats/{id}` · `GET|POST /api/clients` · `DELETE /api/clients/{id}` · `GET /api/clients/{id}/commandes` ·
`GET|POST /api/cuisiniers` · `DELETE /api/cuisiniers/{id}` · `POST /api/commandes` · `GET /api/commandes/{id}` ·
`POST /api/evaluations/plats` · `POST /api/evaluations/livreurs` · `DELETE /api/evaluations/plats/{id_plat}/{id_client}` ·
`DELETE /api/evaluations/livreurs/{id_cuisinier}/{id_client}` · `GET /api/evaluations/top-plats` ·
`GET /api/statistiques/{livraisons-par-cuisinier | commandes | commandes-par-client | commandes-par-nationalite | moyenne-commandes | moyenne-clients | montant-cumule-clients}` ·
`GET /api/metro/stations?nom=` · `GET /api/metro/chemin?depart=1&arrivee=2`

Exemple : `curl -X POST -H 'Content-Type: application/json' -d '{"moyen_paiement":"CB","id_utilisateur":1,"lignes":[{"id_plat":1,"quantite":2}]}' http://127.0.0.1:8080/api/commandes`

## 8. Ce qui change par rapport à ton application console (à expliquer en défense)

- **Mots de passe hachés** (bcrypt via pgcrypto) au lieu de texte clair ; **requêtes paramétrées** partout (plus d'injection SQL) ;
  mot de passe de base lu dans un **fichier secret**, plus dans le code.
- **Non repris volontairement** : `exportJSON`/`exportXML` (exportaient les mots de passe), `Process.Start`, génération d'images
  (`System.Drawing`), menu console, Welsh-Powell, ExcelDataReader (le réseau du métro est converti en `Data/arcs.tsv` ; l'Excel d'origine reste dans `Data/MetroParis.source.xlsx`).
- `top-plats` classe par **note moyenne** (avant : notes individuelles). La distance du métro utilise la formule haversine
  avec latitude/longitude dans le bon ordre. PostgreSQL distingue les majuscules : comparaisons faites avec `lower(...)`.
- Rollback = rollback **d'image** ; la base n'est pas restaurée (c'est le rôle de `pg_dump`/`pg_restore`, TD3).

## 9. Limites connues (pour la section « ce qui n'est pas testé »)

Pas de lockfile NuGet (`dotnet restore --use-lock-file` possible) ; pas de tests d'intégration contre PostgreSQL ;
`/api/auth` non porté (pas de connexion/jeton) : l'API n'est accessible que sur la boucle locale ;
le secret est en 0644 dans un dossier 0700 pour être lisible par l'UID 10001 ; PostgreSQL démarre en root puis abaisse ses privilèges.
