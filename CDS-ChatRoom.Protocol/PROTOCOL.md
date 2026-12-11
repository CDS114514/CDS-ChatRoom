# CDS-ChatRoom 通信协议

## 基本规则

- 每个数据包：`1 字节包 ID + 包内容`
- 所有整数均为小端序
- 字符串：`ushort UTF-8 字节长度 + UTF-8 内容`，最大 65535 字节
- 包 ID：

| ID | 包 | 方向 | 内容 |
|---|---|---|---|
| 0x01 | LOGIN | C2S | `string jwt` |
| 0x02 | HEARTBEAT | 双向 | `byte kind`：0x01 ping，0x02 pong |
| 0x03 | CHAT | 双向 | `long timestamp + uint senderUid + string content` |
| 0x04 | USER | S2C | `byte flag + 对应内容` |
| 0x05 | NAMEUPDATE | C2S | `string nickname` |
| 0x06 | DISCONNECT | 双向 | `string reason` |

## CHAT

双向使用同一结构：

```text
long   timestamp
uint   senderUid
string content
```

- 客户端发送：`timestamp = 0`，`senderUid = 0`，只关心 `content`
- 服务端发送：填入真实时间戳和发送者 UID

## USER

`byte flag`：

- `0x01 LIST`
  - `ushort onlineCount`
  - 重复 `onlineCount` 次：
    - `uint uid`
    - `string nickname`
- `0x02 ADD`
  - `uint uid`
  - `string nickname`
- `0x03 REMOVE`
  - `uint uid`
- `0x04 NAMEUPDATE`
  - `uint uid`
  - `string nickname`

## NAMEUPDATE

`0x05` 包含一个字符串：玩家新昵称。

协议说明里写成了 S2C，但“通知服务器”语义上是 C2S，因此实现为 C2S。
服务端向其他客户端广播改名使用 `0x04 USER + flag 0x04`。

## DISCONNECT

双向使用同一结构：

```text
string reason
```

- C2S：发送空字符串，即 `06 00 00`
- S2C：发送断开原因
