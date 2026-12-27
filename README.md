# Real-Time WebSocket

Clients subscribe to a topic over a WebSocket, and the server broadcasts messages only to the clients that subscribed to that topic.

![image](https://iansucode.github.io/assets/ws/ws1.gif)
![image](https://iansucode.github.io/assets/ws/ws2.gif)

## What's inside

- **RealTime.NetCore.Server**: an ASP.NET Core (.NET 10) minimal API.
  - `GET /ws`: WebSocket endpoint. A client sends `subscribe:<topic>` to choose its topic (sending it again switches topic).
  - `GET /send/{topic}/{message}`: sends `<time>;<message>` to every client subscribed to `topic` and returns how many received it.
  - Also serves the demo pages below, so everything runs from one address.
- **RealTime.Web**: plain HTML pages.
  - `deliver.html`: send a message, or send random numbers every second.
  - `receiver.html`: connect, subscribe and list incoming messages.
  - `chart.html`: subscribe and draw incoming numbers as a live line chart (Chart.js).

Clients that close the tab or lose the network are removed, and parallel sends to the same client are queued, because a WebSocket accepts one send at a time.

## Run it

With the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```bash
cd RealTime.NetCore.Server
dotnet run
```

Or with Docker:

```bash
docker build -t realtime .
docker run -p 5050:5050 realtime
```

Then open http://localhost:5050, open **Receiver** or **Chart** in one tab and **Deliver** in another, use the same topic, and send.

To use another port: `dotnet run --urls http://localhost:6000`.
