# Games

`bottlenoselabs.Sdk.Game` is the SDK for games. It does everything [every SDK](reference.md#every-sdk) does, plus what a game needs to run well and ship on Windows, macOS and Linux.

A game project can be a single line:

```xml
<Project Sdk="bottlenoselabs.Sdk.Game" />
```

The SDK picks the output type, the target framework (the .NET version of the SDK in `global.json`), the assets folder, the icon and the platform packaging, and adds [the engine](#the-engine). Every setting below can be changed in the project file.

## The engine

Every game gets DNA Engine, in the `bottlenoselabs.DnaEngine` package. It's built on [SDL 3](https://github.com/libsdl-org/SDL), and has:

- windows, input, audio, 2D rendering, the GPU, [jobs](#jobs) that use all of the CPU's cores, and [entities](#entities) with systems that run as jobs, in the `bottlenoselabs.DnaEngine` namespace;
- DNA Framework, which it's built on: [memory](#memory), [results](#results) and [checks](#checks), from the `bottlenoselabs.Sdk.Game.Dna.Framework` package, in the namespace `bottlenoselabs.Sdk.Game.Dna.Framework` and namespaces of their own, such as `bottlenoselabs.Sdk.Game.Dna.Framework`, which games have without a `using`;
- [text](../src/cs/production/DnaEngine/DnaEngine.Text/README.md), drawn with the GPU, sharp at any size and angle (`bottlenoselabs.DnaEngine.Text`), and [texts in the player's language](../src/cs/production/DnaEngine/DnaEngine.Text/README.md#texts-in-the-players-language);
- [user interfaces](../src/cs/production/DnaEngine/DnaEngine.UI/README.md) such as menus and HUDs, on the screen or in the world (`bottlenoselabs.DnaEngine.UI`);
- [3D models](#3d-models) from `.glb` files (`bottlenoselabs.DnaEngine.Models3D.Gltf`);
- [tools](game-tools.md) shown over the game while it runs, and an editor, in the `bottlenoselabs.DnaEngine.Editor` package;
- [tests](testing-games.md) that play the game, without showing a window (`bottlenoselabs.DnaEngine.Testing`).

The engine depends on SDL's bindings, in the `bottlenoselabs.SDL` and `bottlenoselabs.SDL.Ttf` packages. They bring SDL's and SDL_ttf's native libraries for Windows, macOS and Linux (x64 and Arm64), and publishing puts the right ones next to the game.

A published game only has the C# it uses. The engine's version is the SDK's own, since they're released together. To use another, set `DnaEnginePackageVersion`.

Derive from `Application` and override `OnStart`, `OnUpdate`, `OnDraw` and the input methods:

```csharp
using bottlenoselabs.DnaEngine;

using var game = new Game();
return game.Run().IsError ? 1 : 0;

sealed class Game : Application
{
    private Window _window = null!;

    protected override void OnStart()
    {
        using var options = new WindowOptions { Title = "My game", IsEnabledCreateRenderer = true };
        if (!CreateWindow(options).TryGetValue(out var window))
        {
            Exit();
            return;
        }

        _window = window;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var renderer = _window.Renderer!;
        renderer.DrawColor = Rgba8U.CornflowerBlue;
        renderer.Clear();
        renderer.Present();
    }
}
```

What the game and the engine log goes to a [log file](#log-files). To see it while the game runs too, give `ApplicationOptions` a `LoggerFactory`. The [`bl-game` template](getting-started.md) logs to the console with the `Microsoft.Extensions.Logging.Console` package.

SDL's own messages go to the same loggers, named after SDL's log categories: `SDL.Video`, `SDL.Render`, `SDL.Input`, and so on. By default only its warnings and errors are logged. To see more, such as which video and render backends SDL chose, set `SdlLogLevel` on `ApplicationOptions` (for example to `LogLevel.Debug`) and let your logger show that level too. SDL's `SDL_LOGGING` environment variable, for example `SDL_LOGGING='*=info'`, wins over `SdlLogLevel` when set.

Sound is played through an `AudioStream`: `OpenAudioStream` opens one, and `OpenAudioDevice` is for several at once. Put in samples that the game makes, or those of a WAV file from `FileSystem.LoadAudio`:

```csharp
// Once, such as in OnStart
if (OpenAudioDevice().TryGetValue(out _speakers) && FileSystem.LoadAudio("Assets/Jump.wav").TryGetValue(out _jump))
{
    _ = _speakers.CreateStream(_jump.Spec).TryGetValue(out _jumpStream);
}

// When the player jumps
_jumpStream?.Put(_jump!.Bytes);
```

The [SDL examples](https://github.com/bottlenoselabs/sdk/tree/main/src/cs/examples/SDL) have more, also for cameras, and for loading files while the game goes on.

Input arrives in methods such as `OnKeyDown` and `OnMouseDown`, for what happens once. To do something for as long as a key is held, such as walking, ask for it in `OnUpdate` with `Keyboard.IsButtonDown(KeyboardButton.W)`. `OnMouseWheel` is for scrolling.

To let someone enter text, such as a name, call `StartTextInput` on the window, add what `OnTextInput` gets to the text, and call `StopTextInput` at the end. Keys aren't enough for this: what they write depends on the keyboard's language. Backspace and return still come to `OnKeyDown`.

`OnTouchDown`, `OnTouchMove` and `OnTouchUp` are for the fingers on a touch screen. The first finger is a mouse too, so a game with only a mouse works there. In a game with both, leave out mouse events whose `MouseId` is -1.

`Gamepad.Rumble` lets a gamepad rumble: `_ = gamepad.Rumble(0.8f, 0.4f, TimeSpan.FromSeconds(0.3))`. Not all gamepads can: `CanRumble` says whether one can, and `Rumble` gives an error with `ErrorCode.NotSupported` for one that can't.

A game that looks around with the mouse calls `SetRelativeMouseMode` on its window: the mouse is hidden then, and `OnMouseMove` says how far it moves, without an end. `OnFileDropped` is for files that someone drops on the window.

A game can have its own mouse cursor, which the operating system draws, so it moves as soon as the mouse does even when frames are slow. `Cursor.Create` makes one from an image, such as one from `FileSystem.LoadImage`, with the pixel that points, and larger images for displays at 150% or 200%, so it's sharp on them. `Cursor.CreateSystem` makes one of the operating system's, such as a hand or an I-beam. Set it with the application's `Cursor`, and dispose of it after it's not the cursor anymore:

```csharp
if (FileSystem.LoadImage(Assets.GetFullPath("Cursors/Pointer.png")).TryGetValue(out var image) &&              // 32 by 32 pixels
    FileSystem.LoadImage(Assets.GetFullPath("Cursors/Pointer@2x.png")).TryGetValue(out var largerImage))       // 64 by 64
{
    if (Cursor.Create(image, 2, 2, largerImage).TryGetValue(out var cursor))
    {
        Cursor = cursor;
    }

    image.Dispose();
    largerImage.Dispose();
}
```

To run a game without a display, for example in CI, set the environment variable `SDL_VIDEODRIVER` to `dummy`: windows and rendering work, but draw to memory.

On macOS, a game run from a terminal (`dotnet run`) is brought to the front when it starts, so its window has the keyboard instead of the terminal. Published `.app` bundles don't need this: macOS brings them to the front itself. To turn it off, set the environment variable `SDL_MAC_BACKGROUND_APP` to `1`.

## Results

What can go wrong as a game runs, such as a file that's missing or a GPU that can't do something, gives a `Result<T>`: what was made, or an `Error` that says why. A method that makes nothing gives a `Result`. The engine never throws an exception for it, and never gives null. `TryGetValue` gives what was made, and `IsError` and `Error` say whether it failed and why, with an `ErrorCode` and text in UTF-8:

```csharp
var modelResult = device.LoadModel("Models/Crate.glb");
if (!modelResult.TryGetValue(out var model))
{
    _status.Clear();
    _ = _status.AppendFormat("The crate isn't there: {0}"u8, modelResult.Error);
    return;
}
```

- **`Value` is what was made,** once `IsError` says it isn't an error. Reading it from an error fails a [check](#checks).
- **A method of the game that gives a result returns what it made or an `Error`,** as both become one. To pass on an error that it got, it returns `result.Error`.
- **The game makes an error with its text in UTF-8:** `new Error(ErrorCode.NotFound, "There's no level 9."u8)`, or, with values, `Error.Create(ErrorCode.OutOfRange, "{0} players, at most {1}."u8, count, maximum)`, a [template](#memory) like the strings'. An error's text is kept for the thread that made it, without allocating: the 8 newest errors of a thread keep their whole text, and an older one says what its code means. `TryFormat` writes the text, and an error can be a value of a template.
- **A result that isn't read is a warning (`BLDNA0015`),** so that no error goes unnoticed. To ignore one on purpose, such as when the game goes on without a sound, write `_ =` before the call.
- **What looks something up still starts with `Try` and gives a `bool`,** such as `Commands.TryGet` and `TryGetSwapchainTexture`: that it isn't there isn't an error.
- **A mistake in the game's code fails a [check](#checks).** A method that gives a result gives an error then too.

`Run` gives a result too, an error when the game couldn't start, so that the program can exit with a code that says so.

## SDL

For anything the engine doesn't cover, use SDL's bindings, 1:1 with its C API. They're the static class `bottlenoselabs.SDL.Interop`, so use them with `using static`:

```csharp
using static bottlenoselabs.SDL.Interop;

var version = SDL_GetVersion();
```

The bindings use SDL's own types, such as `SDL_Color` and `SDL_FColor`, not the engine's `Rgba8U` and `Rgba32F`, and the types that C strings and booleans need, such as `CString` and `CBool`, from `bottlenoselabs.Bindings.Runtime`. SDL_ttf's bindings are the static class `bottlenoselabs.SDL.Ttf.Interop`.

## Jobs

Jobs use all of the CPU's cores: for work that a frame waits for, such as moving thousands of particles, and for work that takes longer than a frame, such as making a level. A job is a `partial` struct, with what it needs in its fields. `JobData<T>` is data that jobs share: a job with it in a field writes it, and a job with it in a `ReadOnlyJobData<T>` field reads it. From those, the engine has each job wait for the jobs scheduled before it that write what it reads, and for those that read or write what it writes. So jobs that read the same data run at the same time, and jobs that write it run in the order they were scheduled in:

```csharp
partial struct MoveParticles : IJobForEach
{
    public JobData<Vector3> Positions;
    public ReadOnlyJobData<Vector3> Velocities;
    public float DeltaTime;

    public void Execute(int index)
    {
        Positions[index] += Velocities[index] * DeltaTime;
    }
}

// Once, such as in OnStart
_positions = new JobData<Vector3>(10_000, "Particle positions");
_velocities = new JobData<Vector3>(10_000, "Particle velocities");

// In OnUpdate
var job = new MoveParticles { Positions = _positions, Velocities = _velocities, DeltaTime = (float)deltaTime.TotalSeconds };
Jobs.ScheduleForEach(job, _positions.Length, batchSize: 1024).Wait();
```

- **`Jobs.Schedule` and `Jobs.ScheduleForEach`** run a job on all cores right away: an `IJob` once, and an `IJobForEach` once for each item, in batches of the size that you choose. They give a handle, whose `Wait` waits for the job, and the main thread runs jobs too while it waits.
- **`Jobs.Background`** runs jobs that take longer than a frame on threads of their own, at a lower priority, so that they don't hold up the frame's jobs. On macOS, they can run on the CPU's efficiency cores.
- **`Jobs.MainThread`** runs jobs on the main thread at the start of a frame, before `OnUpdate`, in the order they were scheduled in: for what only the main thread may do, such as giving the GPU what a background job made.
- **`after:`** has a job wait for another one too, besides those that its data has it wait for. `Jobs.Combine` makes one job of several, to wait for all of them.

The main thread learns that a job is done when it waits for it, or at the start of the frame after the job finished, as its handle's `IsDone` says. A default handle is never done. Until then, what the job writes isn't the main thread's, also when the job already finished, so that a [replay](#what-a-replay-needs-from-the-game) goes the same way on a faster or a slower computer. To use what a background job made, check its handle's `IsDone` in `OnUpdate`, or schedule what uses it on `Jobs.MainThread`:

```csharp
// The upload reads what the first job writes, so it runs at the start of the frame when the main thread learns that that one's done
Jobs.Background.Schedule(new MakeTerrain { Heights = _heights, Seed = Random.Next() });
Jobs.MainThread.Schedule(new UploadTerrain { Heights = _heights, Buffer = _terrainBuffer });
```

A job that gives back what it made, such as a level, is an `IJob<TResult>`: `Execute` returns it, and its handle's `TakeResult` gives it to the main thread. Schedule it with the type of its result too, as C# can't work that out:

```csharp
partial struct MakeLevel : IJob<Level>
{
    public int Seed;

    public Level Execute()
    {
        return Level.Generate(Seed);
    }
}

// When the player starts a level
_makeLevelJob = Jobs.Background.Schedule<MakeLevel, Level>(new MakeLevel { Seed = Random.Next() });

// In OnUpdate
if (_makeLevelJob.IsDone)
{
    _level = _makeLevelJob.TakeResult();
    _makeLevelJob = default;
}
```

`TakeResult` waits for the job if it isn't done. Take each result once, as the engine reuses where it kept it, so that scheduling makes no garbage: taking it again fails a check, as below. Set the handle to `default` after taking its result, so that `IsDone` stops being true.

A job that finds things, and can't know how many, adds them to a `JobList<T>`. All the batches add to the one list, on whichever threads they run, and the list has the items in the order of the batches. So they're in the same order each time, as if one thread had found them:

```csharp
partial struct FindFastParticles : IJobForEach
{
    public ReadOnlyJobData<Vector3> Velocities;
    public JobList<int> Fast;

    public void Execute(int index)
    {
        if (Velocities[index].LengthSquared() > 100)
        {
            Fast.Add(index);
        }
    }
}

// Once, such as in OnStart
_fast = new JobList<int>(Jobs, "Fast particles");

// In OnUpdate
_fast.Clear();
Jobs.ScheduleForEach(new FindFastParticles { Velocities = _velocities, Fast = _fast }, _velocities.Length, batchSize: 1024).Wait();
foreach (ref readonly var index in _fast)
{
    // ...
}
```

- **`Count` and `CopyTo`** are for the main thread too, once the job is done: `CopyTo` copies as many items as fit, such as into a GPU buffer, and returns how many.
- **A job that adds to a list waits for those scheduled before it that add to the same one,** so their items come one job after the other. The main thread can add between jobs, with `Add`.
- **The list is a field of the job,** not of an object that the job has, as that's how a batch's items are told apart from another's. Adding to one that isn't fails a check, and leaves the item out.
- **`Clear` keeps the list's memory,** so a list that's filled each frame makes no garbage once it has grown. The memory is the engine's own, from the [Jobs budget](#memory), so dispose of the list when the game is done with it, such as in `OnExit`.

What a job does:

- **It uses only what it has:** its own fields, and the `JobData<T>` in them. Not `Application.Random` (give it a seed instead), the time, or the game's objects that the main thread changes. Only the main thread schedules and waits for jobs.
- **An `IJobForEach` writes only its own item,** at its index, as batches run at the same time, or adds to a `JobList<T>`. To add items up, such as for a total, add up those of each batch, at the batch's index, and those after the job, in order, so that the total is the same each time.
- **An exception in a job ends the game,** as one on the main thread does, when the main thread waits for the job or a frame starts. The log file has which job threw it.

Scheduling makes no garbage: the engine keeps jobs in arrays that grow to the most that there were at once, and reuses them. `JobData<T>` starts at a cache line, so that cores don't share one. Make it once and keep it, as it's garbage when it goes. Its items can be written, so to read them on the main thread while a job reads them too, use it as a `ReadOnlyJobData<T>`.

The threads start with the first job, and sleep when there are none, so that the game leaves the rest of the computer alone. By default, there's a thread for each of the CPU's logical processors but one, as the main thread helps, and a quarter of its cores, from 1 to 4, for background jobs. To change those, set `ApplicationOptions.JobWorkerThreadCount` and `BackgroundJobThreadCount`, or the environment variables `BOTTLENOSELABS_DNAENGINE_JOB_WORKER_THREADS` and `BOTTLENOSELABS_DNAENGINE_BACKGROUND_JOB_THREADS`. The [log file](#log-files) has the CPU and the numbers of threads.

In Debug builds, the engine [checks](#checks) how the game uses jobs, such as that the main thread doesn't write `JobData<T>` that a job may still read, and that a job doesn't schedule another one.

A job struct that isn't `partial` is a compile error (`BLDNA0014`): the package's source generator adds what lists its `JobData<T>` to it.

## Memory

The engine keeps its own memory, not the .NET garbage collector's: entities, the lists of jobs and what a frame needs come from memory that it allocates itself, with `NativeMemory`, so that nothing has to collect it. `Memory` has it: there's one, which the application initializes when it starts and shuts down when it ends, and the game can use it too, for unmanaged structs.

The memory has budgets, each an upper bound that's known when the game starts: `Engine`, `Entities`, `Jobs`, `Frames` and, where the GPU shares the computer's memory, as on Apple silicon, `Gpu`. Together they're the game's size, which is the player's to choose: `--memory <MB>` on the command line sets it, and each budget grows or shrinks with it. Without it, the size is what the budgets add up to. A size below `MemoryOptions.MinimumSize` is raised to it, and one above the computer's memory is lowered to that, and the [log file](#log-files) says so. To change the budgets, or to add the game's own, set `ApplicationOptions.Memory`:

```csharp
var options = new ApplicationOptions
{
    Memory = new MemoryOptions { EntitiesBudget = 768 * MemoryOptions.Megabyte, Budgets = [new MemoryBudgetOptions("Levels", 128 * MemoryOptions.Megabyte)] },
};
```

When a budget runs out, `Memory.IsStruggling` becomes true and the log says which one, so the game can tell the player that it needs more. In Debug builds, it fails a [check](#checks) too. A budget counts what its allocators have taken.

What lends memory is an allocator:

- **`MemoryAllocator`** takes memory from the computer, with `NativeMemory`, and counts it against its budget. It's made from a budget with `Memory.CreateAllocator`, and lends any size, which it can grow with `Reallocate`. Calls to the computer are slow, so the others take big pieces from an allocator once and lend from those. `Memory.Allocator` is the engine's own.
- **`MemoryStack`** takes its capacity from an allocator once, lends from one end, or both, and takes back everything after a `Mark` at once: for what's made and dropped together, such as a level.
- **`MemoryPool`** lends blocks of one size, and takes each one back: for many things of the same kind. It takes memory for the number of blocks you give it once, when it's made, and lends nothing more when they're all lent: `IsFull` says so. Its blocks start at a cache line, unless you give another alignment. Neither a stack nor a pool can fragment.
- **`MemoryHeap`** lends any size. Blocks up to 256 KB come from regions of 1 MB that it takes from its allocator, where blocks that are given back merge with free neighbors so that bigger ones fit again. Bigger blocks come from the allocator itself. `Memory.Heap` is the engine's own.
- **`Memory.Frame`** lends for this frame, or this one and the next, and takes it all back by itself, so there's nothing to free: for what a frame works out, such as the text it draws. Each thread has its own, of `MemoryOptions.FrameSizePerThread`.

What they lend is a `MemoryBlock`, or a `Span<T>` of unmanaged structs, so the game never has a pointer:

```csharp
// Once, such as in OnStart
_levelMemory = Memory.CreateAllocator(Memory.FindBudget("Levels"), "Levels");
_levels = Memory.CreateStack(_levelMemory, "Level", 64 * MemoryOptions.Megabyte);

// When the player starts a level
_levels.Clear();
var tiles = _levels.Allocate<Tile>(width * height);

// In OnUpdate
var nearby = Memory.Frame.Allocate<int>(64);
```

`MemoryAllocatedStringFixedSize` is text in UTF-8, of a size that's set when it's made, in an allocator's memory: for text that changes, such as a score, without making garbage. Text that doesn't fit is cut short at a whole character, and fails a check:

```csharp
_score = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 64);

// In OnUpdate
_score.Clear();
_score.AppendFormat("Score: {0}"u8, score);
```

`AppendFormat` takes a template in UTF-8 and up to four values, as C#'s strings aren't used. `{0}` to `{3}` are the values, in any order, a format can follow a colon, as in `{1:N1}`, and `{{` and `}}` are braces. A value is anything that writes itself as UTF-8 (`IUtf8SpanFormattable`): numbers, a `Name`, these strings and an `Error`. `Append` adds UTF-8 text or one value.

`MemoryAllocatedStringDynamicSize` is the same, but grows when text doesn't fit: to twice its size, or more if the text needs it. It's made with `MemoryAllocatedStringDynamicSize.Create(Memory.Allocator)`, and once it's big enough for the game's text, it makes no garbage either.

Dispose of what the game made when it's done with it. In Debug builds, the engine checks how the game uses memory: a block that's freed twice, or by the wrong allocator, a frame's memory that's used after its frame, and blocks that are still lent when their allocator is disposed, with the file and line that each one came from. A source generator gives each call that allocates or frees the file, relative to the project, and the line that it's in, when checks are on. Release builds have none, so a published game has no paths in it. A method of the game that allocates for its callers can take `MemoryCallSite callSite = default` last, and pass it on: its own callers then get theirs. Freed memory is filled with `0xDD`, so that what still uses it shows.

To see the memory, the [developer commands](#commands-and-the-developer-menu) `memory` and `memory-trace <path>` write it as JSON: the CPU's caches, the computer's and the GPU's memory, each budget, and each allocator with what it lends and where from, and the latest allocations and frees of each thread. The editor's [performance tool](game-tools.md#the-performance-tool) shows the budgets. The log file starts with the hardware and the budgets.

## Entities

What's in a game, such as ships, bullets and sparks, are entities in the application's `World`. An entity is a handle, like a job's: once the entity is destroyed, its handle stops working instead of pointing at the next entity that takes its place. Its components say what it is. They're unmanaged structs, such as a position or a velocity, and a component without fields, such as `Frozen`, is a tag. Systems change entities each frame:

```csharp
record struct Position(Vector2 Value);
record struct Velocity(Vector2 Value);
struct Frozen;

[Without<Frozen>]
partial struct MoveSystem : ISystem
{
    public void Execute(ref Position position, in Velocity velocity, in FrameTime time)
    {
        position.Value += velocity.Value * time.DeltaSeconds;
    }
}

// In OnStart
var ship = World.Create(new Position(Vector2.Zero), new Velocity(new Vector2(100, 0)));
World.AddSystem(new MoveSystem());

// When the ship is hit
World.Add<Frozen>(ship);
```

On the main thread, `World` has `Create`, `Destroy`, `IsAlive`, `Set`, `Add` for tags, `Get`, `GetRef`, `TryGet`, `Has` and `Remove`. Entities with the same components are kept together, in a table with a column for each component, in chunks of 16 KB, so that systems read memory in order. Adding or removing a component moves the entity to another table.

`Get` is for reading a component and `GetRef` for changing it. Both give the component where the world keeps it, without copying it: `Get` gives a `ref readonly` and `GetRef` a `ref`.

```csharp
var speed = World.Get<Velocity>(ship).Value.Length();
World.GetRef<Position>(ship).Value += new Vector2(0, 10);
```

Setting a field or property through `Get` is a compile error. Calling a method that can change the component through it isn't one in C#, which calls the method on a copy, so it's a warning (`BLDNA0025`), also on an `in` parameter and on what a `ReadOnlySpan<T>` gives. Use `GetRef`, or mark the method `readonly` when it changes nothing.

A system is a `partial` struct, and its `Execute` method's parameters say what it uses: `ref` for a component that it writes, `in` for one that it only reads, and `Entity` for the entity. It goes through each entity that has all of those components, and `[With<T>]` and `[Without<T>]` on the struct choose further. `FrameTime` is a singleton (see below) that the engine sets each frame. The package's source generator writes what finds the entities, and a system that isn't `partial` (`BLDNA0016`), doesn't have one `Execute` method (`BLDNA0017`), or has a parameter that it can't give (`BLDNA0018`) is a compile error.

- **`World.AddSystem`** runs a system each frame, after `OnUpdate`. Systems of `SystemPhase.Update`, the default, run first, then those of `SystemPhase.LateUpdate`, and in each phase in the order that they were added in.
- **`World.Schedule`** runs a system once, as a job, and gives its handle.
- **`World.Run`** runs it on the main thread now, such as one that draws, with the renderer in a field.

Systems are [jobs](#jobs), with a batch for each chunk, so they use all of the CPU's cores. A system that writes a component waits for those added or scheduled before it that use the component, and one that reads it waits for those that write it, so systems end the same way each time. On the main thread, `Set` and `GetRef` wait for the systems that use the component, and `Get` only for those that write it. `Create`, `Destroy`, `Add`, `Remove`, and a `Set` that gives an entity a component that it didn't have, wait for all of them.

A system can't add or destroy entities itself, as other batches go through the same tables at the same time. It takes a `WorldChanges` parameter for that, which has `Create`, `Destroy`, `Set`, `Add`, `Remove`, `SetParent` and `RemoveParent`. The world makes the changes on the main thread after the phase, or after the system for `World.Run`, in the order of the systems and their batches, so that they're the same each time and [replays](#what-a-replay-needs-from-the-game) work. An entity from `WorldChanges.Create` can be given components and a parent right away, before it's made:

```csharp
partial struct BurstSystem : ISystem
{
    public void Execute(Entity entity, in Position position, in Rocket rocket, WorldChanges changes)
    {
        changes.Destroy(entity);
        for (var i = 0; i < rocket.SparkCount; i++)
        {
            var angle = MathF.Tau * i / rocket.SparkCount;
            var spark = changes.Create();
            changes.Set(spark, position);
            changes.Set(spark, new Velocity(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 200));
        }
    }
}
```

A system adds what it finds to a [`JobList<T>`](#jobs) in one of its fields, such as the entities that the camera sees. The list has them in the order of the entities, whichever threads found them:

```csharp
partial struct FindVisibleSystem : ISystem
{
    public JobList<Sprite> Visible;
    public RectangleF View;

    public void Execute(in Position position, in Sprite sprite)
    {
        if (View.Contains(position.Value))
        {
            Visible.Add(sprite);
        }
    }
}

_visible.Clear();
World.Schedule(new FindVisibleSystem { Visible = _visible, View = view }).Wait();
```

`[Changed<T>]` on a system makes it skip what wasn't written since it last ran, so that a world that's mostly still costs little:

```csharp
record struct Cell(int X, int Y);                        // The square of the map that an entity is in

[Changed<Position>]
partial struct FindCellSystem : ISystem
{
    public void Execute(in Position position, ref Cell cell)
    {
        cell = new Cell((int)MathF.Floor(position.Value.X / 64), (int)MathF.Floor(position.Value.Y / 64));
    }
}
```

The world doesn't compare values, and doesn't follow each entity. For each chunk, it remembers when each component was last taken to be written, which costs nothing per entity. So the system goes through all of a chunk's entities when the `Position` of any of them was written, and skips the chunks where none was. These count as writing `T`:

- **A system that takes `T` by `ref`,** for every chunk that it goes through, also when it changes nothing.
- **`World.Set` and `WorldChanges.Set`,** and **`World.GetRef` and `Components<T>.Get`,** which give a `ref`, for the entity's chunk, also when nothing is changed through it. A job with a `Components<T>` field, or a system with one that's added or scheduled, counts for every chunk, as the world can't know which entities it writes.
- **An entity that arrives in the chunk:** a new one, one that got or lost a component, and one that moved to fill the place of an entity that left.

Reading doesn't count: `in`, `World.Get`, `TryGet`, `Has` and `ReadOnlyComponents<T>`. So only take a component with `GetRef` to change it.

- **The first time,** the system goes through everything.
- **What the system writes itself** doesn't make it run again.
- **A write by a system that ran before it** is seen in the same frame, and one by a system that ran after it in the next frame.
- **With more than one `[Changed<T>]`,** a change of either counts.
- **The world remembers when a system last ran by the system's type.** Two of the same system in a world, such as one that's added and one that `World.Run` runs, share that, so the second only sees what was written after the first.
- **It only goes through entities that have `T`,** like `[With<T>]`.
- **`T` is a component that's in the tables.** On a `[Singleton]`, `[DontFragment]` or `[Relationship]` component, it's a compile error (`BLDNA0024`).

Other kinds of components:

- **`[Singleton]`:** a world has one of it, such as the game's gravity. `World.SetSingleton` sets it, `World.GetSingleton` gives a `ref` to it, and a system takes it as an `in` or `ref` parameter.
- **`[DontFragment]`:** it's kept outside of the tables, so adding and removing it doesn't move the entity, for a component that comes and goes often, such as one that says that an entity burns. A system that takes it goes through the entities with the system's other components, and skips those without it.
- **Parents:** `World.SetParent(child, parent)` gives the child a `Parent` component. `GetChildren` gives the children, in the order that they were added in, and `GetDepth` how far an entity is from the top. Destroying a parent destroys its children.
- **`[Relationship]`:** pairs of entities, such as one that likes another: `World.Add<Likes>(source, target)`, or `Set` with a value. `GetTargets` and `GetSources` give the other side of the pairs. With `IsExclusive = true`, a source has one target, which a new one replaces. With `IsDestroyedWithTarget = true`, destroying the target destroys its sources, and otherwise it only removes the pairs. Relationships don't move entities between tables either.

Transforms place entities. `Transform3D` has a `Matrix4x4`, and `Transform2D` a `Matrix3x2`, from the entity's parent, or from the origin for one without a parent: `new Transform3D()` puts it where its parent is. The world gives an entity with one a `WorldTransform3D` or a `WorldTransform2D` too, and works it out after each frame's systems, on all cores, from the entity's transform and its parents'. It only does that for what moved: the chunks where a transform was written or an entity got another parent, as for [`[Changed<T>]`](#entities), and the entities below those. Read it to know where the entity is in the world, such as in `OnDraw`, and leave setting it to the world. An entity whose parent has no transform is placed from the origin. A `Camera3D` with a `Transform3D` is a camera, which looks along -Z of its transform:

```csharp
var ship = World.Create(new Transform3D(Matrix4x4.CreateTranslation(0, 0, -10)));
var turret = World.Create(new Transform3D(Matrix4x4.CreateTranslation(0, 1, 0)));
World.SetParent(turret, ship);
var camera = World.Create(new Transform3D(Matrix4x4.CreateWorld(new Vector3(0, 2, 5), -Vector3.UnitZ, Vector3.UnitY)), new Camera3D());

// In OnDraw, the turret is at (0, 1, -10), and the camera gives what a shader needs
var cameraWorld = World.Get<WorldTransform3D>(camera).Matrix;
var viewProjection = World.Get<Camera3D>(camera).GetViewProjection(cameraWorld, aspectRatio);
```

A `Frustum` is what a camera sees, from its view-projection matrix. `CanSee` says whether a box is in it, also when only a corner of the box is, so a game can skip what the camera can't see (culling). The box has its sides along the axes, and is given by its lowest and highest corner:

```csharp
var frustum = new Frustum(viewProjection);
var isCrateSeen = frustum.CanSee(crateMin, crateMax);                 // A box in the world

// With where a model is in the world first, it takes boxes of the model, as the model was made
var shipFrustum = new Frustum(World.Get<WorldTransform3D>(ship).Matrix * viewProjection);
```

It never says that it can't see a box that the camera does see. It can say that it sees one that's just outside, next to an edge or a corner of the view.

### Lights

A light is an entity too, placed by its `Transform3D`. A `DirectionalLight` shines everywhere along -Z of its transform, as a camera looks, such as a sun. A `PointLight` shines to all sides from where its entity is, and a `SpotLight` from there along -Z, in a cone. `SkyLight` is a [singleton](#entities) for the light from all around: the color of the sky from above, and the color of the ground from below.

```csharp
var towardsGround = Vector3.Normalize(new Vector3(-0.5f, -0.8f, -0.6f));
var sun = World.Create(
    new Transform3D(Matrix4x4.CreateWorld(Vector3.Zero, towardsGround, Vector3.UnitY)),
    new DirectionalLight(Rgba32F.White, Intensity: 1.5f));
var lamp = World.Create(
    new Transform3D(Matrix4x4.CreateTranslation(0, 3, 0)),
    new PointLight(new Rgba32F(1, 0.8f, 0.6f, 1), Intensity: 4, Range: 10));
World.SetParent(lamp, ship);                             // It moves with the ship
World.SetSingleton(new SkyLight(new Rgba32F(0.45f, 0.55f, 0.7f, 1), new Rgba32F(0.2f, 0.18f, 0.15f, 1), Intensity: 1));
```

- **`Color` and `Intensity`:** a light gives its color times its intensity. A white surface that faces a `DirectionalLight` of intensity 1 is white. For a `PointLight` and a `SpotLight`, that's at a distance of 1: their light gets weaker with the square of the distance, so 4 times weaker at twice as far. Colors are linear, as in a glTF material.
- **`Range`:** how far a `PointLight` or a `SpotLight` shines. Its light fades to nothing there.
- **`InnerAngle` and `OuterAngle`:** how wide a `SpotLight`'s cone is, in radians from its middle. The light is whole inside the inner angle, and fades to nothing at the outer one.
- `new DirectionalLight()`, `new PointLight()` and `new SpotLight()` are white lights of intensity 1, with a range of 10 and a cone of 45 degrees to each side. `new SkyLight()` is a blue sky over brown ground.

[`ModelRenderer`](#3d-models) lights models with every light of the world, and a game that draws with its own shaders can take them with a system. A light without a transform lights nothing, and neither does one without intensity or range. Lights have no shadows yet, so they shine through walls, and every pixel of a model works out every light, so many lights make drawing slower.

### Names

A `Name` component names an entity for [the editor's entities tool](game-tools.md#the-entities-tool): `World.Set(player, new Name("Player"u8))`, and a UTF-8 literal is a `Name` too: `Name name = "Player"u8;`. It's text of at most 31 bytes of UTF-8, kept in the entity's memory, so it makes no garbage. It has [`MemoryAllocatedStringFixedSize`](#memory)'s `Append`, `AppendFormat` and `Clear`, and in Debug builds text that doesn't fit fails a [check](#checks) and keeps the characters that fit. It's stored apart from the entity's other components, as if it were `[DontFragment]`, so naming an entity doesn't move it between tables. `ToString` gives the text, and `TryFormat` writes it to a span.

A system reads other entities, such as the target that it follows, through fields: `ReadOnlyComponents<T>` from `World.GetReadOnlyComponents<T>()`, `Components<T>` to write them, `ReadOnlyRelationships<T>` from `World.GetRelationships<T>()`, and `World.Hierarchy` for parents and children.

Frames with systems make no garbage: chunks come from blocks of memory that the world keeps, and the world reuses what it keeps the changes in. Each of those grows to the most that the game had at once. In Debug builds, the engine [checks](#checks) how the game uses the world, such as that a system's singletons are set, and that a system that `World.Run` runs makes its changes with `WorldChanges`, not with the world's own `Create`, `Destroy`, `Add` or `Remove`, which would change the tables that it goes through.

`src/cs/games/Fireworks` has thousands of entities, made and destroyed by systems. `src/cs/games/Metropolis` is a city of up to a million entities, most of which stand still: a vehicle that parks gets a component that the systems that move vehicles leave out, with `[Without<T>]`. In `src/cs/games/Outpost`, the camera is on the player's head, a child of the player, and the terminal's screen and the markers are where entities are.

## Assets

Put the files you edit, such as shaders, images and sounds, in `Assets/Raw` next to the project file. [Assetyard](../src/cs/production/Assetyard/Assetyard.Tool/README.md) cooks them into `Assets/Cooked`, with the same folders and names: HLSL shaders into `.shader` files with the code for each GPU driver, 3D models made with Blender (`.blend` files, or `.model.cs` scripts in C#) into `.glb` files, [images with settings](../src/cs/production/Assetyard/Assetyard.Tool/README.md#textures) into compressed `.texture` files, and anything else copied as it is. [Models](../src/cs/production/Assetyard/Assetyard.Tool/README.md#models) need Blender installed.

```text
src/cs/MyGame/
├── MyGame.csproj
└── Assets/
    ├── Raw/                       ← you edit these, and commit them
    │   ├── Shaders/Sprite.hlsl
    │   └── Textures/player.png
    └── Cooked/                    ← Assetyard writes these; in .gitignore
        ├── Shaders/Sprite.shader
        └── Textures/player.png
```

The `bl-game` template pins Assetyard in `.config/dotnet-tools.json`:

```bash
dotnet tool restore         # once, after cloning
dotnet assetyard cook       # cook every asset
dotnet assetyard watch      # cook each asset again when you save it, while the game runs
```

When you build or publish, `Assets/Cooked`'s contents are copied next to the executable, into `Assets/`: the game loads `Assets/Shaders/Sprite.shader`, not `Assets/Cooked/...`. `Assets/Raw` is never copied. Other files directly in `Assets/` are copied as they are, so games that don't use Assetyard work too. The reusable CI workflows cook assets before building when the repository's tool manifest has Assetyard.

Load assets by their path in the cooked assets. Shaders have [one HLSL file](../src/cs/production/Assetyard/Assetyard.Tool/README.md#shaders) with all their stages, or [a C# file](../src/cs/production/Assetyard/Assetyard.Shaders/README.md), which is an experiment:

```csharp
if (!device.LoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Vertex).TryGetValue(out var vertexShader) ||
    !device.LoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Fragment).TryGetValue(out var fragmentShader))
{
    return;
}

var path = Assets.GetFullPath("Textures/player.png");
```

### 3D models

Use [`bottlenoselabs.DnaEngine.Models3D.Gltf`](../src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md) to load and draw `.glb` files:

```csharp
var modelResult = device.LoadModel("Models/Crate.glb");
```

It loads meshes and their [levels of detail](../src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md#levels-of-detail), objects, materials, textures, skeletons, morph targets (Blender's shape keys) and animations.

A `GpuModel` and a `GpuModelPose` are handles, like an [`Entity`](#entities), so components can hold them, and [systems can pose models](../src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md#skeletons-and-animations) on all cores. `model.Unload()` frees a model and its poses. `ModelRenderer` draws every entity that has a [transform](#entities) and a model or a pose, from a `Camera3D`, with a shader that lights it with the world's [lights](#lights), and skips the [parts that the camera can't see](../src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md#culling); a game can draw models with its own shaders too.

### Loading as a job

`LoadModel` and `LoadTexture` hold up the frame until the model or the texture is on the GPU. `LoadModelAsJob` and `LoadTextureAsJob` don't: a [background job](#jobs) reads and decompresses the file, a job on the main thread at the start of a later frame creates the GPU's buffers and textures, and the engine copies the data to them over the next frames, at most `GpuDeviceOptions.UploadBytesPerFrame` in a frame, 32 MB by default. They give a `LoadJob<GpuModel>` or a `LoadJob<GpuTexture>`, whose `IsDone` is true once it's done:

```csharp
// When the player opens a level
_loadModelJob = device.LoadModelAsJob("Models/Castle.glb");

// In OnUpdate
if (_loadModelJob.IsDone)
{
    if (_loadModelJob.TakeResult().TryGetValue(out var model))
    {
        _model = model;
    }

    _loadModelJob = default;
}
```

`TakeResult` gives a [result](#results): the model, or an error that says why, which the log has too. It waits if the load isn't done, so `LoadModel` is `LoadModelAsJob` and `TakeResult` at once. As with a job's result, take it once, and take each one that you start, as what it made stays in the GPU's memory until then. A file that's missing or damaged gives an error, never an exception. The budget counts the bytes of the cooked file, also for a texture that's decompressed for the GPU, so that a [replay](#recording-what-the-player-does) takes the model in the same frame on any GPU. Shaders don't load as jobs: `LoadGraphicsShader` and `LoadComputeShader` load them right away.

### Uploading as a job

To copy data that the game makes to the GPU without holding up the frame, such as a level's terrain, use an upload job. `device.UploadJob()` gives an `UploadJobBuilder`: add each buffer and texture to copy to, then `Schedule` it, in the same frame, which gives the `UploadJob`. A builder that isn't scheduled in the frame that it was made in fails a check.

```csharp
// When the terrain is made
_uploadTerrainJob = device.UploadJob()
    .AddBuffer(vertexBuffer, vertices)
    .AddBuffer(indexBuffer, indices)
    .AddTexture(heightTexture, heights, isGeneratingMipmaps: true)
    .Schedule();

// In OnUpdate
if (_uploadTerrainJob.IsDone)
{
    _isTerrainReady = !_uploadTerrainJob.Result.IsError;
    _uploadTerrainJob = default;
}
```

The engine copies the data at the start of the next frames, before `OnUpdate`, in the order that it was scheduled in, and within the same `UploadBytesPerFrame` as loads. Don't change the data, or draw with the buffers and textures, until `IsDone` is true. `Wait()` copies the rest right away. It and `Result` give an error when the GPU couldn't take the data. `AddTexture` takes the pixels of one level, in the texture's format; `isGeneratingMipmaps` makes its other levels from them, for a texture made with `GpuTextureUsages.ColorRenderTarget` too.

`AddTexture` also takes a `CookedTexture`, with all its levels. `Assets.ReadFile` reads a file of the cooked assets, and `Assets.ReadCookedTexture` reads a `.texture` file's contents, decompressed when `device.SupportedTextureFormats` says that the GPU can't read their format:

```csharp
if (Assets.ReadFile("Textures/Grass.texture").TryGetValue(out var bytes) &&
    Assets.ReadCookedTexture(bytes, device.SupportedTextureFormats).TryGetValue(out var cooked) &&
    device.CreateTexture("Grass", cooked).TryGetValue(out var texture))
{
    _uploadGrassJob = device.UploadJob().AddTexture(texture, cooked).Schedule();
}
```

A library that loads its own kind of asset can give a `LoadJob<T>` too, as [`bottlenoselabs.DnaEngine.Models3D.Gltf`](../src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md) does. Schedule a background job that reads the file, and a job on `Jobs.MainThread` after it that creates what it loads, schedules its upload, and returns a `Loaded<T>`: what it loaded and its `UploadJob`, or an error. `new LoadJob<T>(createJob)` gives its `LoadJob<T>`, whose `IsDone` is true once the upload is done too.

### Hot reload

In Debug, the game loads its assets straight from the project's `Assets/Cooked`, and watches it. Run `dotnet assetyard watch` next to the game: when you save a shader, it's cooked again, and at the start of the next frame the game reloads it and creates the pipelines that use it again. Your code keeps the same `GpuGraphicsPipeline` objects. A shader that doesn't compile keeps the old one, and Assetyard shows the error. Models loaded with `bottlenoselabs.DnaEngine.Models3D.Gltf` are reloaded the same way, into the same `GpuModel`. For other assets, override `OnAssetChanged(string path)` in your `Application`.

Release builds load the copy next to the executable, and never watch. To turn hot reload off in Debug, set `ApplicationOptions.IsEnabledAssetHotReload` to `false`.

### Vertex types

Describe a vertex with a `partial` struct and `[GpuVertex]`. At compile time, the package's source generator makes it implement `IGpuVertex`: one vertex element per field, in order, so the first field is shader location 0 (`TEXCOORD0` in HLSL). `SetVertexAttributes` reads that layout, with no reflection, so it works with NativeAOT:

```csharp
[GpuVertex]
internal partial struct Vertex
{
    public Vector3 Position;   // location 0, float3
    public Rgba8U Color;       // location 1, 4 bytes read as 0 to 1
}

pipelineOptions.SetVertexAttributes<Vertex>();
pipelineOptions.SetVertexBufferDescription<Vertex>();
```

Fields can be `float`, `int`, `uint`, `Vector2`, `Vector3`, `Vector4`, `Rgba8U` or `Rgba32F`. Other field types, auto-properties and structs that aren't `partial` are compile errors (`BLDNA0001` to `BLDNA0005`).

`src/cs/games/Lava` (a shader), `src/cs/games/Metropolis` (a shader that draws many boxes in one draw call), `src/cs/games/Diorama` (a 3D model) and `src/cs/games/Outpost` (user interfaces, with `bottlenoselabs.DnaEngine.UI`) in this repository are small games to try it with.

To see how to use SDL's GPU API, from a triangle to compute shaders, look at the [SDL GPU examples](../src/cs/examples/SDL.Gpu/README.md).

To use another folder than `Assets`, set `GameAssetsDirectory`:

```xml
<PropertyGroup>
  <GameAssetsDirectory>Content</GameAssetsDirectory>
</PropertyGroup>
```

## Icon

Put a square `icon.png` next to the project file. One PNG is used for every platform: the Windows `.exe`, the macOS `.app` and the Linux AppImage. 1024×1024 or larger looks best; the SDK makes the smaller sizes.

Without one, the game gets a neutral game controller icon.

To use a file somewhere else, set `GameIcon` to its path. To use a hand-made Windows `.ico` file, set `ApplicationIcon`.

## Running and debugging

In Debug, the game runs on the JIT with a console window, so `Console.WriteLine` output and logs are visible. Builds are fast, and your IDE's debugger and hot reload work as usual.

```bash
dotnet run --project ./src/cs/MyGame
```

### Checks

In Debug builds, the engine checks how the game uses it, as SDL checks the parameters of its functions. A check that fails, such as of a texture that was disposed and is drawn, or of a number out of its range, logs an error, and stops in the debugger if there's one. The engine then does nothing, or gives an empty value, `false` or an error, and the game goes on. Release builds leave the checks out, for speed, and a game that uses the engine wrong there can crash. To choose, set `IsEnabledChecks`:

```xml
<PropertyGroup>
  <IsEnabledChecks>true</IsEnabledChecks>
</PropertyGroup>
```

A check is for a mistake in the game's code, not for what can go wrong as it runs, such as a missing file: that gives an [error](#results). The engine doesn't check for null, as the compiler does, with nullable reference types.

The game and its libraries can check too, and Release builds leave their checks out as well:

```csharp
if (Checks.IsEnabled && health < 0)
{
    Checks.Fail($"A player's health is at least 0, not {health}.");
    return;
}
```

### Capturing a frame for a GPU debugger

When a frame looks wrong, a GPU debugger shows how it was drawn: each draw call in order, with its textures, buffers, shaders and pipeline, and the picture after it. It needs a capture of the frame, and the engine makes one of the next frame that the game draws:

```bash
dotnet run --project ./src/cs/MyGame -- --command "capture-frame"
```

- **`capture-frame` is a [developer command](#commands-and-the-developer-menu),** so the developer menu's console and a test run it too. With a path, such as `capture-frame /tmp/Lava.gputrace`, the capture goes there. The path ends with `.gputrace`, and a capture doesn't replace what's there already.
- **[The editor](game-tools.md#the-editor) has a Frame capture tool,** with a button that captures the next frame, and buttons that open the capture and show its folder.
- **The game can ask too,** with `CaptureNextFrame(device)`, or with `device.CaptureNextFrame(path)` for a path of its own. Both give a `GpuFrameCapture`: its `Path`, whether it `IsDone`, and its `Result` once it is.

**For now, frames are only captured on macOS 14 and later, with Metal,** for Xcode's Metal debugger: open the `.gputrace` in Xcode. `device.CanCaptureFrames` says whether a device can, and where it can't, `CaptureNextFrame` gives an error.

A capture has one frame: what the GPU device does from the frame's uploads to the end of `OnDraw`, in every window. One frame is captured at a time. A game that isn't drawing, such as one whose window is minimized, captures the next frame that it does draw. The log says where the capture went, or why there's none.

Without a path, captures go in the `FrameCaptures` folder of the game's folder for the player, where its [`Logs` folder](#log-files) is too. One is named after the game and the time, in UTC, such as `MyGame_2026-12-11_19-40-02Z.gputrace`. The engine never deletes them, and one has a copy of each texture and buffer that the frame used, so delete those you're done with.

Only [builds with developer commands](#builds-with-developer-commands) capture frames: builds for players have none of this code. In a build with developer commands, on macOS, the engine sets the environment variable `MTL_CAPTURE_ENABLED` to 1 for the game's process before SDL starts, which is what makes Metal allow captures. Apple says that this costs a tiny bit of processor time. Metal reads the variable when the process first uses Metal, so a game that does before `Application.Run` has to set it itself, or have `MetalCaptureEnabled` in its `Info.plist`.

### How much GPU memory the game uses

`device.MeasureMemory()` gives how many bytes the GPU device has allocated, for the game's textures and buffers. [The editor's performance tool](game-tools.md#the-performance-tool) plots it.

**For now, it's only measured on macOS, with Metal.** `device.CanMeasureMemory` says whether a device can, and where it can't, `MeasureMemory` gives 0.

## Commands and the developer menu

Commands change the game while it runs, and say what's going on in it: to start at a level, to try values until one feels right, or to see one that isn't on the screen. A method or a property becomes one with an attribute, in a `partial` class:

```csharp
partial class Game : Application
{
    [DeveloperCommand("Starts a level")]
    private void Level(int number) => StartLevel(number);

    [DeveloperCommand("How fast the game runs: 1 is normal", Minimum = 0, Maximum = 4, Step = 0.25)]
    private float Speed { get; set; } = 1;

    [GameCommand("Whether the screen shakes when the player is hit")]
    private bool ScreenShake { get; set; } = true;
}
```

- **A method is an action.** Its parameters are the command's arguments, and what it returns is what the command says. They can be strings, booleans, numbers, enums, and other types that can parse themselves (`ISpanParsable<T>`), and the last ones can be optional. To say that it can't be done, return a `CommandResult`: a string or a `CommandProblem`, such as `CommandProblem.NotPossible("There's no level 9.")`. A method that returns a [`Result` or a `Result<T>`](#results) fails with its error.
- **A property is a variable.** Its name alone says its value, and its name and a value set it, such as `speed 0.5`, if it has a setter.
- **The name is the member's in lowercase,** with a dash between words, so `ScreenShake` is `screen-shake`. Set `Name` for another one. `Minimum` and `Maximum` are the smallest and the largest numbers it takes, and `Step` how much the developer menu changes one at a time.
- **`[DeveloperCommand]` is for whoever makes and tests the game,** such as a cheat: builds for players leave it out. `[GameCommand]` is in every build, such as for a setting that a player can also give on the command line.
- **A source generator writes the code that runs them,** without reflection, so NativeAOT can publish it. What it can't do, such as an argument of a type that can't be read from text, is a compile error (`BLDNA0006` to `BLDNA0013`).

`help` lists the commands, and `help speed` tells what one does. The application's own are there when it runs. Another object with commands, such as a level, adds them with `Commands.Add(level)` and removes them with `Commands.Remove(level)` when it's gone.

To run commands when the game starts, put each after `--command`. They run after `OnStart`, before the first frame, and the [recording of what the player does](#recording-what-the-player-does) has them, so its replay starts the same way:

```bash
dotnet run --project ./src/cs/MyGame -- --command "level 3" --command "speed 0.5"
```

A [test](testing-games.md) runs them with `SendCommand`, and the game itself with `RunCommand`, which logs them too. It gives a `CommandResult`: what the command said, in `Output`, or its `Problem`. A problem has its `Kind`, such as `UnknownCommand` or `ArgumentNotParsed`, its `Message`, the `Command` and how to use it (`Usage`), the `Parameter` and the `Argument` that it's about, and the `Error` of a method that gave one.

### Builds with developer commands

Debug builds have developer commands, and so do Release builds with [the tools over the game](game-tools.md#release-builds), which set `IsEnabledImGui`, such as those for play tests. Other Release builds, for players, don't: NativeAOT leaves out the commands, the code that only they use, and the developer menu. To choose otherwise, set `IsEnabledDeveloperCommands`:

```xml
<PropertyGroup>
  <IsEnabledDeveloperCommands>true</IsEnabledDeveloperCommands>
</PropertyGroup>
```

`Commands.IsEnabledDeveloperCommands` says whether the game has them.

### The developer menu

The developer menu is over the game while it runs. Its pages have the game's commands: a page for each class, or the one that `Menu` says, such as `Menu = "Rendering/Shadows"` for a page in another. Each line is an action, or a variable with its value as it is now. Its console has what the game logged, and runs any command that's typed.

```csharp
using bottlenoselabs.DnaEngine.UI;

// Once, after the device claims the window
_ = DeveloperMenu.Create(device, window, font).TryGetValue(out _developerMenu);

// Before the engine and the game get each event
protected override bool OnPreviewEvent(in SDL_Event e)
{
    return _developerMenu?.HandleEvent(e) == true;
}

// Each frame, after the game's render pass
_developerMenu?.Draw(commandBuffer, swapchainTexture, deltaTime);
```

- **The key under Escape (`` ` ``) opens and closes it,** and so does pressing in both sticks of a gamepad.
- **On a page,** Up and Down move to a line, and Enter runs an action, turns a variable on or off, or goes to its next choice. For an action's arguments, or a number or a text to type, it goes to the console. Left and Right change a number a step at a time, and Escape goes back. A gamepad does the same with its D-pad and its south and east buttons.
- **In the console,** Tab completes a command's name, and the choices of an argument, such as an enum's. Up and Down go back to the lines that ran.
- **While it's open, it has the keys, the gamepad's buttons, and the mouse over it,** so the game doesn't get them. A game that looks around with the mouse, in relative mouse mode, has to leave that mode while the menu `IsOpen`, so that the mouse can point at it.
- **It changes the game with commands,** as if they were typed, so the log file has each change, and a [replay](#recording-what-the-player-does) does it again.
- **It makes no garbage in a frame.**

Its font needs ASCII's glyphs. In a build without developer commands, `Create` gives an error, and the game goes on without it. `src/cs/games/Outpost` in this repository has one.

## Log files

Each time a game runs, it writes a log file, so that you can find out what happened on someone else's computer, such as in a play test. The file has:

- **What the game runs on:** its version, the operating system, the processor, the memory, the displays and the GPU.
- **What the game and the engine log,** with the time since the game started. That's what's `Information` and more severe, unless the game's `LoggerFactory` says otherwise.
- **How it ended:** that the game exited, the exception that ended it, with its stack trace, or [how it crashed](#when-the-game-crashes), such as in native code.

```text
Application: MyGame 1.2.0
Started: 2026-12-07 22:35:11 UTC, which is 2026-12-07 17:35:11 -05:00 where it runs
Engine: DNA Engine 26.12.1, on .NET 11.0.0 (NativeAOT)
Operating system: macOS 26.6.1 (osx-arm64)
Processor: 10 logical cores, Arm64
Memory: 32768 MB

00:00:00.078 info DnaEngine: SDL 3.4.20, with the video driver "cocoa"
00:00:00.078 info DnaEngine: Display 1: Built-in Retina Display, 1470 by 956 at 60 Hz, with pixel density 2 and content scale 1
00:00:00.113 info DnaEngine: GPU device: Apple M4, with Metal
00:02:41.530 warn MyGame.Level: The door of room 4 has no key.
00:04:12.139 crit DnaEngine: Unhandled exception. The application ends.
    System.NotSupportedException: This level has no exit.
       at MyGame.Level.FindExit()
       at MyGame.Game.OnUpdate(TimeSpan)
```

The files are in the `Logs` folder of the game's folder for the player:

| Platform | Folder |
| --- | --- |
| Windows | `%APPDATA%\<Company>\<Product>\Logs` |
| macOS | `~/Library/Application Support/<Company>/<Product>/Logs` |
| Linux | `~/.local/share/<Company>/<Product>/Logs` |

`Company` and `Product` are the project's properties. A project without a `Company` has no folder for it, and `Product` is the project's name unless you set it.

A file is named after the game and when it started, in UTC, such as `MyGame_2026-12-07_22-35-11Z_79570.log`. The folder keeps those of the last 10 runs, and the crash reports of macOS of the last 10 crashes. `Application.LogFilePath` is the file of this run: a game can show it, or open its folder, for a player who wants to send it.

- **Nothing is lost in a crash.** Each message goes to the operating system as it's logged. That also holds for a game that can't start, such as one whose native library is missing.
- **Writing a message makes no garbage,** so one that's logged in a frame only costs its own string.
- **A file stops at 16 MB,** so a game that logs in every frame doesn't fill the player's disk. The exception that ends the game is still written.
- **A published game's stack traces have no line numbers,** only the names of the methods.
- **A log can have the player's own things in it,** such as the names of folders in an exception's message. Say so when you ask for one.

To use another folder, set `ApplicationOptions.LogDirectory`. To have no log file, set `IsEnabledLogFile` to `false`. A game that a [test](testing-games.md) runs has none, unless it sets `IsEnabledLogFile` to `true`.

### When the game crashes

A game that runs starts a copy of itself that watches it, the **crash watcher**, so that the log file says how the game ended, also when it crashed in native code. The watcher waits without using the processor. When the game exits, it tells the watcher, and both end. When the game crashes, the watcher finds out what it can about how, writes it in the log file, and shows the player a dialog. Its **Show log file** button opens the log file's folder, so that a play tester can send the file:

```text
MyGame closed because of an error.

Segmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).

Its log file has what happened:
/Users/player/Library/Application Support/MyGame/Logs/MyGame_2026-12-07_22-35-11Z_79570.log
```

| How the game ended | The log file | The dialog |
| --- | --- | --- |
| It exited, also with `Environment.Exit` | `The application exited.` | No |
| An exception, on any thread | The exception, with its stack trace. The game ends with exit code 70, so that the operating system doesn't also say that it crashed | Yes |
| A crash in native code, a stack overflow, or `Environment.FailFast` | `The application crashed.`, with what the operating system or .NET said about it | Yes, when the watcher could find out how |
| It was stopped, such as with Force Quit or the Task Manager | `The application ended without saying how.` | No |

How the watcher finds out how the game crashed:

- **On Windows,** from the game, which tells the watcher about a crash in native code before Windows ends it: what it was, such as `An access violation (0xC0000005), reading address 0x0000000000000008.`, and [where it happened](#where-a-crash-in-native-code-happened-on-windows). When the game can't, the watcher only has the game's exit code, such as `An access violation (0xC0000005).`
- **On macOS,** from the crash report that macOS writes, such as `Segmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).` It's usually there after a few seconds, but the watcher waits for it for up to a minute, as it takes longer on a busy computer. It copies it next to the log file, with the same name and `.ips`. For a game in a `.app`, macOS can also show its own dialog that the game quit unexpectedly. macOS keeps a limited number of crash reports of an application: 25 on macOS 26. Once it has them, it mostly writes none for a crash like an earlier one, and counts it on the earlier one's report instead. The watcher then goes by that report and copies it, and the log file says that it's of an earlier crash.
- **On Linux,** only from what .NET wrote to stderr before the game ended: that's `Environment.FailFast`, and a stack overflow in a game that runs with JIT, not in a published one, which NativeAOT compiled. For a crash in native code, the log file says that the game ended without saying how, and there's no dialog.

On macOS and Linux, what the game writes to stderr goes through the watcher, which passes it on. The log file of a crash also has its last 20 lines.

- **The watcher is the game's own executable,** started with the environment variable `BOTTLENOSELABS_DNAENGINE_CRASH_WATCHER`. The `Application` constructor sees it and watches the game instead of running it, so the game's code before that, such as in `Program.cs`, runs in both. It uses about 12 MB of memory, and adds 81 KB to a game that NativeAOT compiled.
- **It doesn't start when a test runs the game,** when a debugger is attached, when the game has neither a log file nor the dialog, or when the game's `Application` class isn't in its executable's assembly, such as in a unit test that creates one.
- **Without the watcher,** an exception still ends the game with the dialog, but only on the game's own thread: on macOS, the dialog has to be on that thread, which could be waiting for the other one. A crash in native code ends the game at once, and its log file then ends without saying how.
- **Handlers of `AppDomain.UnhandledException`** that the game adds after it creates its `Application` don't run when an exception ends the game: add them before.
- **There's never a dialog while the game is hidden,** as when a test runs it, or with SDL's dummy video driver.

To have no watcher, set `ApplicationOptions.IsEnabledCrashWatcher` to `false`. To have no dialog, set `IsEnabledCrashDialog` to `false`.

### Where a crash in native code happened, on Windows

On Windows, the log file of a crash in native code also has the stack of the thread that crashed:

```text
00:04:12.139 crit DnaEngine: The application crashed. An access violation (0xC0000005), reading address 0x0000000000000008.
    The stack of the thread that crashed:
    SDL3.dll+0x1A2B3C
    MyGame.exe+0x4F210
    MyGame.exe+0x4E9D8
    kernel32.dll+0x1259D
    ntdll.dll+0x5AF38
```

Each line is a file, and how far into that file the code is. The first line is where the game crashed, and each next line is what called the line before it, for up to 64 lines. A line that's only an address, such as `0x0000000000000008`, is in no file: the game called a function through a pointer that doesn't point to one.

To turn `MyGame.exe+0x4F210` into a function and a line of your code, a debugger needs the `.pdb` file of that exact build. It isn't in the published game: it [stays in `artifacts/bin/`](#making-the-game-hard-to-reverse-engineer), so keep it for each build that you give to players.

The log file has no stack, and only what the exit code says, when the game couldn't tell the watcher:

- **The game runs with JIT, and the crash is on a thread that runs C#,** such as in a native function that your C# code called. .NET then ends the game itself, before Windows asks the game. A published game, which NativeAOT compiled, doesn't have this limit.
- **The crash is in the game's own executable,** which in a published game is your C# code and .NET's. .NET deals with those itself: as an exception, or by ending the game.
- **It's a stack overflow,** as the game then has no stack left to find it out with.
- **Windows ends the game without asking it,** as it does for `Environment.FailFast`, for `abort()` in native code, and when it finds that the heap is corrupt.

On Windows on Arm64, the game asks Windows for the stack instead of reading it itself, and after a call through a bad pointer it may have only the first line.

## Recording what the player does

To see a play test again exactly as the player played it, have the game record what the player does, and replay it. It's off unless you turn it on, such as in the builds for play testers: set `ApplicationOptions.IsRecordingInput` to `true`, or run the game with the environment variable `BOTTLENOSELABS_DNAENGINE_RECORD_INPUT` set to `1`. The recording has:

- **The player's input:** keys, text, the mouse and its wheel, touch, pens, joysticks and gamepads, and what the player does to the windows, such as resizing or closing them.
- **The time of each frame.**
- **What the game asks** of the mouse with `Window.GetMousePosition`, and of the clipboard with `Clipboard.GetText`.
- **The seed of `Application.Random`.**
- **The languages that the player's computer lists,** when the game picks its [texts' language](../src/cs/production/DnaEngine/DnaEngine.Text/README.md#the-language-the-game-shows) from them.
- **The [commands](#commands-and-the-developer-menu) that it ran when it started,** after `--command`.
- **Which [jobs](#jobs) the game learned were done** at the start of each frame.

It's next to the [log file](#log-files), with the same name and the extension `.dnainput`, such as `MyGame_2026-12-07_22-35-11Z_79570.dnainput`. The folder keeps those of the last 10 runs. `Application.InputRecordingPath` is the file of this run.

- **It stops after 15 minutes** of the game's time, or at 64 MB, so that it doesn't fill the player's disk. That's enough to show what went wrong. The log file says when it stopped.
- **A crash loses nothing that happened before its frame.** Each frame goes to the operating system as it's recorded. One that an exception ended is recorded too, with the input that caused it.
- **Recording makes no garbage.**
- **It has what the player typed and pasted,** such as the name of their character, or a password. Say so when you ask for one.

To replay a recording, run the game with the environment variable `BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT` set to its path, such as in your IDE's run configuration, or set `ApplicationOptions.ReplayInputPath`:

```bash
BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT=~/Downloads/MyGame_2026-12-07_22-35-11Z_79570.dnainput dotnet run --project ./src/cs/MyGame
```

The game goes at the pace of the recording, with its time for each frame, and ignores your keyboard, mouse and gamepads, and doesn't hold or move your mouse, until the recording ends. Then it's yours, to look around or to debug it from there. Close the game to stop sooner. `Application.IsReplayingInput` is `true` until then. A replay isn't recorded, even in a build that records. A play test that an exception ended has that exception again, so set a breakpoint and replay it. A [test](testing-games.md#replaying-a-play-test) can replay it too, as fast as the game can, and check the game's state after it.

### What a replay needs from the game

A replay gives the game the same input with the same times, so the game does the same, as long as that's all it depends on:

- **The same version of the game, on the same platform.** The log file warns about a recording of another version. Another platform can calculate some things a little differently, such as `Math.Sin`, and a difference grows over time.
- **Random numbers from `Application.Random`,** which has the recorded seed, and not from `Random.Shared` or a random number generator of your own. To have the same numbers in another run, such as to make a world again, set `ApplicationOptions.RandomSeed`, or the environment variable `BOTTLENOSELABS_DNAENGINE_RANDOM_SEED`.
- **Time from the `deltaTime` that `OnUpdate` gets.** `Stopwatch` and `DateTime` go on in real time.
- **Input from the engine:** its events, such as `OnKeyDown`, and `Keyboard.IsButtonDown`, joysticks and gamepads. SDL's functions that ask what's down now, such as `SDL_GetKeyboardState` and `SDL_GetMouseState`, don't have the recording's.
- **The game's logic in `OnUpdate`.** A replay that falls behind skips `OnDraw` to catch up.
- **[Jobs](#jobs) for work on other threads,** and not threads or tasks of your own, whose work can arrive in another frame each time, such as a level that loads in the background. The replay learns that jobs are done in the same frames as the recorded run, and waits for those that haven't finished. The log file warns when it goes otherwise, such as when a job uses what isn't its own.
- **Saved games and settings aren't in the recording.** Check `Application.IsReplayingInput` to start the replay as the play test started, and to leave the saved games of whoever watches it alone.

Files that are dropped on the window aren't recorded, and neither are the suggestions of an input method, as for Japanese: they're of what's on the player's computer. The keyboard's layout isn't either: the replay has the player's keys, but what the game asks about the layout, such as with `Keyboard.GetKey`, is of the computer that replays it.

## Publishing

```bash
dotnet publish ./src/cs/MyGame --runtime win-x64      # on Windows
dotnet publish ./src/cs/MyGame --runtime osx-arm64    # on macOS
dotnet publish ./src/cs/MyGame --runtime linux-x64    # on Linux
```

Publishing compiles the game to native code with NativeAOT, optimized for speed. NativeAOT can only build for the operating system it runs on, so a Windows build needs a Windows machine, and so on. Use the [`cs-game-publish.yml`](workflows.md#cs-game-publishyml) workflow to build all of them in CI.

To build for another operating system from yours, such as to send a Windows build to someone from a Mac, publish without NativeAOT:

```bash
dotnet publish ./src/cs/MyGame --runtime win-x64 -p:PublishAot=false
```

The game is then one executable with the .NET runtime and all its .NET code in it, so the player installs nothing, and the native libraries are next to it, as with NativeAOT. It's larger, because the .NET runtime is in it, and starts slower, because the code is compiled as it runs. The native libraries for the other operating system must be there: the packages bring all of them.

The output in `artifacts/publish/MyGame/release_<runtime>/` is in the platform's own app format:

| Platform | You get |
| --- | --- |
| Windows | `MyGame.exe` with your icon, and no console window |
| macOS | `MyGame.app`, a signed app bundle with your icon |
| Linux | `MyGame.AppDir`; the publish workflow turns it into a single `MyGame.AppImage` file |

To get a plain folder instead, set `IsEnabledPlatformPackaging` to `false`.

The game comes with the license texts of what's in it, in a `Licenses` folder. Put those of fonts, sounds and other files you didn't make in a `Licenses` folder next to the project file. See [Licenses](licenses.md#shipping-a-game).

### Windows

The `.exe` has your icon and a manifest built in. The manifest:

- makes the game DPI aware on every monitor, so Windows doesn't stretch it and make it blurry on high-resolution displays;
- allows file paths longer than 260 characters;
- sets the code page to UTF-8 for native libraries that use the older Windows text APIs;
- never asks for administrator rights.

In Release the executable is a Windows GUI app, so no console window opens behind the game. To use your own manifest, set `ApplicationManifest`.

### macOS

`MyGame.app` contains:

- `Contents/MacOS/MyGame`: the executable.
- `Contents/Resources/`: the icon (`MyGame.icns`) and your assets. The assets are linked back into `Contents/MacOS/`, so the game finds them next to the executable.
- `Contents/Info.plist`: the name, version and bundle identifier.

You can change these values:

| Property | Default |
| --- | --- |
| `GameDisplayName` | The project's `Product`, which is the assembly name unless you set it |
| `GameBundleIdentifier` | `com.<company>.<assembly name>` in lowercase, or `com.<assembly name>` when `Company` is not set |
| `GameMinimumMacOSVersion` | `15.0`, the oldest macOS that .NET 11 supports |
| `GameCameraUsageDescription` | Not set. A game that uses a camera needs it: what for, as macOS shows when it asks |
| `Version` | The version shown in Finder, without any pre-release suffix |

The bundle has an ad-hoc code signature, which lets it run on your own Macs, Apple Silicon included. To give the game to other people, macOS also needs a Developer ID signature and Apple notarization, or Gatekeeper refuses to open it. That needs a paid Apple Developer account, and the SDK doesn't do it for you yet.

### Linux

`dotnet publish` makes `MyGame.AppDir`. It contains the game in `usr/bin/`, a launcher (`AppRun`), a `.desktop` file and the icon. You can run it directly with `./MyGame.AppDir/AppRun`.

The [`cs-game-publish.yml`](workflows.md#cs-game-publishyml) workflow turns the AppDir into `MyGame.AppImage`: one executable file that runs on most Linux distributions. To make one yourself, download [appimagetool](https://github.com/AppImage/appimagetool) and run `appimagetool MyGame.AppDir`.

## Making the game hard to reverse engineer

Release builds help keep your code to yourself:

- NativeAOT compiles to machine code. There is no .NET IL in the published game for a decompiler to turn back into C#.
- Debug symbols (`.pdb` on Windows, `.dSYM` on macOS, `.dbg` on Linux) are left out of the published game, and the executable is stripped. They stay in `artifacts/bin/` so you can still read your own crash reports.

To publish the symbols anyway, set `IsEnabledPublishDebugSymbols` to `true`.

## Calling native libraries

Games often call C libraries such as SDL. The SDK turns off runtime marshalling for the game's assembly (`[DisableRuntimeMarshalling]`), so every P/Invoke passes blittable types straight through, with no hidden conversions or allocations. Use pointers, `unsafe` code (which the SDK allows) and C# function pointers for callbacks.

To turn runtime marshalling back on, set `IsEnabledRuntimeMarshalling` to `true`.

SDL's bindings already work this way. A planned improvement is tracked here: [compiling shaders as part of the build](https://github.com/bottlenoselabs/sdk/issues/5).

## Other defaults

- **Invariant globalization.** Numbers and text are formatted the same way on every player's computer, whatever their language settings, so `1.5` is never written as `1,5` in a save file. It also removes the need for the ICU library on Linux. Set `InvariantGlobalization` to `false` if you need culture-specific formatting.
- **No `.xml` documentation files** in the published game.
