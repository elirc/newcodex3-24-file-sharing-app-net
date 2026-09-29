import { useState } from "react";

const files = [
  { name: "brand-guide.pdf", size: "2.4 MB", shared: true },
  { name: "contract-redlines.docx", size: "840 KB", shared: false },
  { name: "launch-assets.zip", size: "46 MB", shared: false }
];

export default function App() {
  const [progress, setProgress] = useState(0);
  const [share, setShare] = useState("No active share selected.");

  function upload() {
    setProgress(0);
    const interval = window.setInterval(() => {
      setProgress((value) => {
        if (value >= 100) {
          window.clearInterval(interval);
          return 100;
        }
        return value + 20;
      });
    }, 180);
  }

  return (
    <main>
      <header>
        <div>
          <h1>Files</h1>
          <p>Presigned uploads, quota checks, folders, and expiring share links.</p>
        </div>
        <strong>2.4 GB / 5 GB</strong>
      </header>

      <section className="toolbar">
        <button onClick={upload}>Upload files</button>
        <div><span style={{ width: `${progress}%` }} /></div>
      </section>

      <section className="browser">
        <aside>
          <button>Home</button>
          <button>Design</button>
          <button>Legal</button>
        </aside>
        <div className="list">
          {files.map((file) => (
            <article key={file.name}>
              <div>
                <strong>{file.name}</strong>
                <small>{file.size}</small>
              </div>
              <button onClick={() => setShare(`${file.name}: https://files.example.test/s/demo-token expires in 7 days`)}>
                {file.shared ? "Manage share" : "Share"}
              </button>
            </article>
          ))}
        </div>
      </section>

      <footer>{share}</footer>
    </main>
  );
}
