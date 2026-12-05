"""Send one ENet CONNECT to host:port and wait for VERIFY_CONNECT (command 3). Usage: enet_probe.py host port..."""
import socket, struct, sys, random, time
def probe(host, port, timeout=3.0):
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.settimeout(timeout)
    sent = int(time.time() * 1000) & 0xFFFF
    hdr = struct.pack(">HH", 0x0FFF | 0x8000, sent)                      # peer id = none yet, SENT_TIME flag
    cmd = struct.pack(">BBH", 2 | 0x80, 0xFF, 1)                         # CONNECT, acknowledge, channel 0xFF, seq 1
    body = struct.pack(">HBBIIIIIIIIII", 0, 0xFF, 0xFF, 1392, 32768, 2, 0, 0, 5000, 2, 2, random.getrandbits(32), 0)
    t = time.time(); s.sendto(hdr + cmd + body, (host, port))
    try:
        data, addr = s.recvfrom(2048)
    except socket.timeout:
        return f"{host}:{port}  NO ANSWER in {timeout:.0f}s"
    ms = (time.time() - t) * 1000
    flags = struct.unpack(">H", data[:2])[0]
    off = 4 if flags & 0x8000 else 2
    cmds = []
    while off + 4 <= len(data):
        c = data[off] & 0x0F; cmds.append(c)
        off += {1: 8, 3: 44, 4: 8}.get(c, len(data))   # ACK, VERIFY_CONNECT, DISCONNECT
    ok = 3 in cmds
    return f"{host}:{port}  {'OK (VERIFY_CONNECT)' if ok else 'answered, commands ' + str(cmds)} in {ms:.0f} ms"
args = sys.argv[1:]
for i in range(0, len(args), 2):
    print(probe(args[i], int(args[i + 1])))
