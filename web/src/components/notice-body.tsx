// Notice text as the developer typed it: line breaks kept, http(s) addresses turned into links. Rendered as React text
// only, never as HTML.
const URL_PATTERN = /(https?:\/\/[^\s<>"']+)/g;
// Closing punctuation right after an address belongs to the sentence, not the link.
const TRAILING = /[.,!?)\]」』]+$/;

export default function NoticeBody({ text, className }: { text: string; className?: string }) {
  const parts = text.split(URL_PATTERN);
  return (
    <div className={className}>
      {parts.map((part, index) => {
        if (index % 2 === 0) return part;
        const trailing = part.match(TRAILING)?.[0] ?? "";
        const url = trailing ? part.slice(0, -trailing.length) : part;
        return (
          <span key={index}>
            <a href={url} target="_blank" rel="noopener noreferrer">{url}</a>
            {trailing}
          </span>
        );
      })}
    </div>
  );
}
