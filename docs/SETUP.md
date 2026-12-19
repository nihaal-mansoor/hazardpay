# Setup and Phase 0 learning guide

Already done for you:

- Unity 6 (6000.5.9f1) and Unity Hub are installed.
- The Unity project exists at `HazardPay/My project/`, created from the **Universal 3D (URP)** template and linked to Unity Cloud.
- Your Unity license is active (Unity Hub is signed in).
- Git and Git LFS are installed; the repo has a `.gitignore` and `.gitattributes`.

---

## Step 1: Unity license

Already done. If Unity ever refuses to open a project with "No valid Unity Editor license", open Unity Hub and sign in again: the license only works while the Hub session is active.

## Step 2: Open the project

1. In Unity Hub, go to **Projects > Add > Add project from disk**.
2. Select the folder `d:\02 Personal Projects\Game\HazardPay\My project`.
3. Click the project to open it. The first open takes a few minutes while Unity imports everything.
4. If Unity asks about the editor version, choose **6000.5.9f1**.

## Step 3: Set up your code editor (VS Code)

VS Code is already installed.

1. In VS Code, install the **Unity** extension (publisher: Microsoft). It also installs **C# Dev Kit**.
2. In Unity: **Edit > Preferences > External Tools > External Script Editor** and choose **Visual Studio Code**.
3. Double-click any C# script in Unity; it should open in VS Code with autocomplete working.

(Alternative: JetBrains Rider is free for non-commercial use and is excellent for Unity.)

## Step 4: First commit

The repo is initialised but has no commits yet. When you're ready:

```
cd "d:\02 Personal Projects\Game"
git add .
git commit -m "Initial project setup"
```

Optional: push to a **private** GitHub repo as an off-site backup.

---

## Phase 0: Learning plan (3 to 5 weeks)

Do the practice projects in a **separate folder** (e.g. `d:\02 Personal Projects\UnityPractice\`), not in this repo. They are throwaway.

### Courses (free, on Unity Learn)

1. **Unity Essentials** pathway: the editor, GameObjects, components, scenes, prefabs.
2. **Junior Programmer** pathway: C# scripting in Unity. You can skim the C# basics; focus on the Unity-specific parts.

If a course has moved, search its name on learn.unity.com.

### Practice projects

| # | Build | You'll learn |
| --- | --- | --- |
| 1 | A ball that rolls with keyboard input and collects pickups | GameObjects, components, Rigidbody physics, collisions, prefabs |
| 2 | A first-person controller in a grey-box room: walk, sprint, jump, crouch, look | CharacterController, Input System, camera, `Update` vs `FixedUpdate` |
| 3 | Shoot targets with a raycast; pick up items into 4 slots | Raycasts, layers, simple UI, ScriptableObjects |
| 4 | The official **Netcode for GameObjects "Get started"** tutorial: two players moving in one scene | NetworkManager, NetworkObject, ownership, RPCs, NetworkVariables |

### Concepts checklist

- [ ] GameObject, Transform, Component
- [ ] Prefabs and prefab variants
- [ ] `Awake`, `Start`, `Update`, `FixedUpdate` lifecycle
- [ ] Rigidbody vs CharacterController
- [ ] Raycasts and layer masks
- [ ] The Input System (action maps, actions, bindings)
- [ ] ScriptableObjects as data
- [ ] Canvas UI basics
- [ ] Scenes and scene loading
- [ ] NetworkObject, ownership, ServerRpc/ClientRpc, NetworkVariable

**Phase 0 is done when** you can build a small scene with a moving player and something to shoot, without following a tutorial.

---

## Web developer's cheat sheet

| Unity | Web equivalent |
| --- | --- |
| GameObject | A DOM element: an empty container |
| Component | A React component or mixin that adds behaviour |
| Prefab | A reusable component template |
| Scene | A page or route |
| `Update()` | `requestAnimationFrame` callback |
| ScriptableObject | A JSON config / data model, edited in the editor |
| Host | The server: source of truth |
| RPC | An API call between players |
| NetworkVariable | State synced to every client, like a live store |
| Inspector | Dev tools panel for editing an object's properties |
