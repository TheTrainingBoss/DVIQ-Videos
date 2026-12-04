# DVIQ Marketing Videos (sample)

Turns dealership inventory stored in PostgreSQL into 15 to 20 second vertical (9:16) social videos.
An AI agent built with the **Microsoft Agent Framework** (C#, .NET 11) reads each car and its photos from the
database, writes the storyboard, captions, voiceover script and social post, then a deterministic FFmpeg
pipeline renders the MP4.

```
Microsoft Foundry project                PostgreSQL 19 (local)
 ├─ chat model  ──► Agent  ◄── tools ──► dviq_marketing
 ├─ image model ──► Seeder               ├─ vehicles        (15 sample cars)
 └─ speech model ─► Agent                └─ vehicle_images  (4 photos per car, bytea)
                     │
                     ▼
               FFmpeg renderer ──► output/<stock>_<time>/<car>_9x16.mp4 + caption + voiceover
```

## Projects

| Project | What it does |
|---|---|
| `src/DviqMarketing.Core` | Settings, Npgsql data access, Foundry clients (Azure OpenAI and Claude as `IChatClient`), FFmpeg helpers, sample inventory |
| `src/DviqMarketing.Seeder` | Creates the `dviq_marketing` database and tables, inserts 15 cars with valid VINs, generates 4 photos per car and stores them as `bytea` |
| `src/DviqMarketing.VideoAgent` | The Agent Framework agent, its tools, text-to-speech and the video renderer |
| `db/schema.sql` | The two tables, runnable on its own with `psql` |

## Prerequisites

- .NET 11 SDK (pinned by `global.json`)
- PostgreSQL 19 running locally
- FFmpeg (`winget install Gyan.FFmpeg`). The app also finds it in the winget folder if your shell has not picked up the new PATH yet.
- A Microsoft Foundry project with a chat model, an image model (e.g. `gpt-image-1`) and a speech model (e.g. `gpt-4o-mini-tts`)
- For Entra ID sign-in: `az login` with an account that has the *Azure AI User* (or *Cognitive Services OpenAI User*) role. Or use an API key.

## 1. Configure secrets

Both programs share one user-secrets store (`dviq-marketing-videos`). Run these from the repo folder:

```powershell
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Username=postgres;Password=YOUR_PASSWORD;Database=dviq_marketing" --project src/DviqMarketing.Seeder
```

```powershell
dotnet user-secrets set "Foundry:ResourceName" "your-foundry-resource" --project src/DviqMarketing.Seeder
```

```powershell
dotnet user-secrets set "Models:Chat:Provider" "OpenAI" --project src/DviqMarketing.Seeder
```

```powershell
dotnet user-secrets set "Models:Chat:Deployment" "gpt-5.1" --project src/DviqMarketing.Seeder
```

```powershell
dotnet user-secrets set "Models:Image:Deployment" "gpt-image-1" --project src/DviqMarketing.Seeder
```

```powershell
dotnet user-secrets set "Models:Speech:Deployment" "gpt-4o-mini-tts" --project src/DviqMarketing.Seeder
```

Optional:

- `Foundry:ApiKey`: use a key instead of `az login`.
- `Foundry:OpenAIEndpoint`: set this if your endpoint is not `https://<resource>.openai.azure.com/openai/v1/`.

`secrets.template.json` lists every key. Non-secret settings (dealer name, phone, website, accent color,
music volume, end card length) are in `appsettings.json`.

### Switching models

| Model family | `Models:Chat:Provider` | `Models:Chat:Deployment` |
|---|---|---|
| Azure OpenAI (GPT) | `OpenAI` | your deployment name |
| Other Foundry models on the OpenAI v1 endpoint (DeepSeek, Grok, Llama, Mistral...) | `OpenAI` | your deployment name |
| Claude on Foundry | `Anthropic` | your Claude deployment name, e.g. `claude-opus-5-5` |

For the `gpt-6-sol` deployment, the OpenAI chat client sets reasoning effort to `none` so function tools work with the Chat Completions endpoint.

You can also override the model for a single run, which makes side-by-side comparisons easy:

```powershell
dotnet run --project src/DviqMarketing.VideoAgent -- DV-1001 --provider Anthropic --model claude-opus-5-5
```

## 2. Seed the database

```powershell
dotnet run --project src/DviqMarketing.Seeder
```

This creates the database and tables, inserts cars `DV-1001` to `DV-1015`, then generates 60 AI photos
(front 3/4, side, rear 3/4, interior) at 1024x1536 and stores them in `vehicle_images.image_data`.
Re-running it only fills in missing photos.

| Option | Effect |
|---|---|
| `--placeholders` | Labelled sample cards drawn with FFmpeg instead of the image model (free, instant) |
| `--stock DV-1001` | Only this car (repeatable) |
| `--regenerate` | Replace photos that already exist |
| `--skip-images` | Only the database, tables and rows |
| `--reset` | Delete all rows first |

## 3. Make videos

```powershell
dotnet run --project src/DviqMarketing.VideoAgent -- --list
```

```powershell
dotnet run --project src/DviqMarketing.VideoAgent -- DV-1001
```

```powershell
dotnet run --project src/DviqMarketing.VideoAgent -- --all
```

Each run writes a folder under `output/`:

- `..._9x16.mp4`: 1080x1920, 30 fps, H.264/AAC, ready for TikTok, Reels, Shorts, Facebook and LinkedIn
- `..._caption.txt`: the post text with hashtags
- `..._voiceover.mp3`: the narration on its own
- `..._storyboard.json`: everything the agent decided, useful when comparing models

To check the video pipeline without the database or any model:

```powershell
dotnet run --project src/DviqMarketing.VideoAgent -- --self-test
```

## How the agent works

`MarketingVideoJob` builds a `ChatClientAgent` (Microsoft Agent Framework) on top of whichever `IChatClient`
you configured, with these tools:

| Tool | Purpose |
|---|---|
| `get_vehicle_details` | Reads the car's record from PostgreSQL |
| `list_vehicle_images` | Lists the stored photos (ids and shot types) |
| `get_dealer_profile` | Dealer name, phone, website for the end card and voiceover |
| `create_marketing_video` | Validates the storyboard, generates the voiceover, fits the timing to 15 to 20 s, renders the MP4 |

The photos are also attached to the request as small previews, so a vision-capable model can choose the
opening shot (turn this off with `--no-vision` or `Video:SendImagesToModel`).

The creative work is the model's: the hook, scene order, camera moves, captions, voiceover script and
social post. The rendering is plain code, so every model produces the same video format. When the
storyboard breaks a rule (caption too long, unknown photo, voiceover longer than the video), the tool
returns the problem and the agent fixes it and tries again. The instructions also forbid claims that are not
in the vehicle record, such as warranties, accident history or discounts.

## Video layout

1. Scene 1: hook in an accent box, car title, first caption
2. Scenes 2 to 4: slow zoom or pan on each photo, one caption each, crossfades
3. End card: blurred hero photo, title, mileage, price, call to action, dealer contact, stock number and VIN
4. Audio: voiceover over background music that gets quieter while the voice speaks

Add licensed music to `assets/music/` (see the README there). Without music the video has voiceover only.

## Notes

- VINs use real manufacturer prefixes, correct model-year codes and valid check digits, but the cars are fictional.
- AI-generated photos are for the proposal demo. Real listings should use photos of the actual vehicle.
- FFmpeg's H.264 encoder (x264) is GPL-licensed. Running `ffmpeg.exe` as a separate program is fine for this
  sample. Review the licensing before shipping this as a commercial product.
