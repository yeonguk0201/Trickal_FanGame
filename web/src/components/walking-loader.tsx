// Loading state: Erpin walks right (the game's four-frame side walk, mirrored) above a message whose letters wave.
// The whole message stays one text node for screen readers; the letter spans are only for the animation.
export default function WalkingLoader({ message, as: Tag = "p" }: { message: string; as?: "p" | "h1" }) {
  return (
    <div className="walking-loader" role="status">
      <div className="walking-loader-track" aria-hidden="true">
        <span className="walking-loader-erpin" />
      </div>
      <Tag className="walking-loader-text" aria-label={message}>
        {Array.from(message).map((char, index) => (
          <span key={index} aria-hidden="true" style={{ animationDelay: `${index * 0.07}s` }}>
            {char === " " ? " " : char}
          </span>
        ))}
      </Tag>
    </div>
  );
}
