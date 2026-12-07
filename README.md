# grahamgame (durak 3d)

school research project about client-server security in multiplayer games. made a 3d online durak game in unity just to test and show how tls encryption and server authority actually work in practice.

## how it works
* **engine & netcode:** unity (c#), fishnet + bayou transport
* **connection:** webgl client connects via wss/tls to port 443
* **proxy & ssl:** vps with nginx reverse proxy + real let's encrypt certificate. nginx terminates tls and forwards traffic locally to port 7770 where the dedicated bayou server runs
* **server authority:** the client only sends inputs (like which card to play) and renders the state. the dedicated server handles the deck, validates every move by durak rules, and rejects anything invalid so you can't cheat by modifying the client
  
<img width="2560" height="1440" alt="image" src="https://github.com/user-attachments/assets/997b748b-c156-4f0a-bb2f-94ef0096ad38" />

---

© 2026-2027 nikitos. all rights reserved. uploaded only for project review, don't copy or reuse without asking.
