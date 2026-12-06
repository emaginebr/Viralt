/**
 * Sets (or creates) `<meta property="…" content="…">` in the document head. Used for the Open Graph
 * tags of the public campaign page (`og:image` = cover, feature 007).
 */
export const setMetaProperty = (property: string, content: string): void => {
  if (typeof document === 'undefined') return;
  let tag = document.head.querySelector<HTMLMetaElement>(`meta[property="${property}"]`);
  if (!tag) {
    tag = document.createElement('meta');
    tag.setAttribute('property', property);
    document.head.appendChild(tag);
  }
  tag.setAttribute('content', content);
};
